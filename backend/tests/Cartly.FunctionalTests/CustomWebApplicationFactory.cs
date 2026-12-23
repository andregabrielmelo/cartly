using System.Security.Cryptography;
using Cartly.Core.Interfaces;
using Cartly.Core.ValueObjects;
using Cartly.Infrastructure.Data;
using Cartly.Infrastructure.Email.Queue;
using Cartly.Infrastructure.Identity;
using Cartly.Infrastructure.Security;
using Cartly.UseCases.Caching;
using Cartly.UseCases.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace Cartly.FunctionalTests;

/// <summary>
/// The real API - HTTP -> FastEndpoints -> Mediator -> EF Core -> Postgres - against a fresh
/// database in the shared Postgres container (<see cref="PostgresTestDatabase"/>), built by the
/// real migrations. Tests sign in for real (<see cref="TestSession"/>), with Identity's session
/// cookie. Emails go to <see cref="EmailSender"/>, and <see cref="Time"/> is the clock the cookie
/// and its security stamp checks are timed with.
/// </summary>
public class CustomWebApplicationFactory<TProgram> : WebApplicationFactory<TProgram>, IAsyncLifetime
    where TProgram : class
{
    /// <summary>The password of users made by <see cref="CreateUserAsync"/>.</summary>
    public const string Password = "correct horse battery staple";

    /// <summary>Where account emails link to (WebApp:Url).</summary>
    public const string ClientUrl = "https://app.test";

    /// <summary>The bearer tokens' signing key (Authentication:Jwt:SigningKey), random per run.</summary>
    public static readonly string JwtSigningKey = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(JwtSettings.MinimumKeyBytes)
    );

    /// <summary>The invitation tokens' hashing key (TokenHashing:Key), random per run.</summary>
    public static readonly string TokenHashingKey = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(TokenHashingSettings.MinimumKeyBytes)
    );

    protected string? ConnectionString { get; set; }

    /// <summary>HybridCache's L2: the shared Redis, unless a factory brings its own.</summary>
    protected string? RedisConnectionString { get; set; }

    // This host's prefix for its keys in the shared Redis (RedisTestCache).
    private readonly string _cacheInstanceName = $"tests-{Guid.NewGuid():N}:";

    /// <summary>Where emails go instead of the queue, templated ones rendered for real.</summary>
    public FakeEmailSender EmailSender => Services.GetRequiredService<FakeEmailSender>();

    /// <summary>Starts at the real time; only moves when a test advances it.</summary>
    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    public virtual async ValueTask InitializeAsync()
    {
        ConnectionString = await PostgresTestDatabase.NewDatabaseConnectionStringAsync();
        RedisConnectionString ??= await RedisTestCache.ConnectionStringAsync();

        using var scope = Services.CreateScope();
        await scope
            .ServiceProvider.GetRequiredService<ApplicationDatabaseContext>()
            .Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // not Development: no seed data, Secure cookies
        builder.UseSetting(
            "ConnectionStrings:cartly",
            ConnectionString
                ?? throw new InvalidOperationException(
                    "The factory is used before InitializeAsync - use it as an xUnit fixture."
                )
        );
        builder.UseSetting("ConnectionStrings:cache", RedisConnectionString);
        // Never connected to: emails go to FakeEmailSender, and the queue's consumer is removed.
        builder.UseSetting("ConnectionStrings:messaging", "amqp://messaging.invalid");
        builder.UseSetting("Mailserver:FromAddress", "noreply@app.test");
        builder.UseSetting("WebApp:Url", ClientUrl);
        builder.UseSetting("Authentication:Jwt:SigningKey", JwtSigningKey);
        builder.UseSetting("TokenHashing:Key", TokenHashingKey);
        // Tests sign in many times from one address; RateLimitingTests set their own limits.
        builder.UseSetting("RateLimiting:AnonymousPermitLimit", "100000");
        builder.UseSetting("RateLimiting:AuthenticatedPermitLimit", "100000");
        builder.UseSetting("RateLimiting:AuthenticationPermitLimit", "100000");
        builder.UseSetting("RateLimiting:GuestPermitLimit", "100000");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<FakeEmailSender>();
            services.AddSingleton<IEmailSender>(provider =>
                provider.GetRequiredService<FakeEmailSender>()
            );

            services.Remove(
                services.Single(service => service.ImplementationType == typeof(EmailQueueConsumer))
            );

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);

            services.Configure<RedisCacheOptions>(options =>
                options.InstanceName = _cacheInstanceName
            );

            // Hashing is deliberately slow; tests create many accounts.
            services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1_000);
        });
    }

    /// <summary>
    /// Saves a user (profile and account through <see cref="IdentityService"/>, confirmed directly
    /// with <see cref="UserManager{TUser}"/>) who can
    /// sign in with <see cref="Password"/>; a <see cref="Role.Member"/> unless told otherwise.
    /// Drops the cached user list afterwards, as registration does.
    /// </summary>
    public async Task<TestUser> CreateUserAsync(Role? role = null, string? email = null)
    {
        using var scope = Services.CreateScope();
        var address = EmailAddress.Create(email ?? $"user-{Guid.NewGuid():N}@example.com");
        var name = UserName.From("Ada Lovelace");
        var identity = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var created = await identity.CreateUserAsync(
            name,
            address,
            Password,
            CancellationToken.None
        );
        var userId = created.ShouldSucceed();
        (
            await identity.AddToRolesAsync(userId, [role ?? Role.Member], CancellationToken.None)
        ).ShouldSucceed();
        // Confirmed directly, as the development seed does: no code, no email.
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var account = await userManager.Users.SingleAsync(candidate =>
            candidate.ProfileId == userId
        );
        account.EmailConfirmed = true;
        (await userManager.UpdateAsync(account)).Succeeded.ShouldBeTrue();
        await scope
            .ServiceProvider.GetRequiredService<HybridCache>()
            .RemoveByTagAsync(CacheTags.UserList, CancellationToken.None);
        return new TestUser(userId, name, address);
    }

    /// <summary>Gives the user's account another role, as an administrator would.</summary>
    public async Task AddToRoleAsync(TestUser user, Role role)
    {
        using var scope = Services.CreateScope();
        (
            await scope
                .ServiceProvider.GetRequiredService<IIdentityService>()
                .AddToRolesAsync(user.Id, [role], CancellationToken.None)
        ).ShouldSucceed();
    }
}

/// <summary>A user made by <see cref="CustomWebApplicationFactory{TProgram}.CreateUserAsync"/>.</summary>
public sealed record TestUser(UserId Id, UserName Name, EmailAddress Email);

public static class CustomWebApplicationFactoryExtensions
{
    /// <summary>A new user, signed in: the session's client sends their session cookie.</summary>
    public static async Task<(TestUser User, TestSession Session)> CreateSignedInSessionAsync(
        this CustomWebApplicationFactory<Program> factory,
        Role? role = null
    )
    {
        var user = await factory.CreateUserAsync(role);
        var session = new TestSession(factory);
        (await session.LoginAsync(user.Email.Address)).EnsureSuccessStatusCode();
        return (user, session);
    }
}
