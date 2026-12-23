using System.Collections.Concurrent;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// One fresh Postgres database per test class, built by the real migrations, with the
/// Infrastructure services registered exactly as the app registers them. Postgres rather than EF
/// Core InMemory, as ADR 006 explains: unique indexes, cascades and raw SQL behave as in
/// production. Domain events go to a substitute dispatcher, and emails to <see cref="Emails"/>.
/// </summary>
public sealed class PostgresDatabaseFixture : IAsyncLifetime
{
    public const string ClientUrl = "https://app.test";

    /// <summary>The bearer tokens' signing key, random per run.</summary>
    public static readonly string JwtSigningKey = Convert.ToBase64String(
        System.Security.Cryptography.RandomNumberGenerator.GetBytes(JwtSettings.MinimumKeyBytes)
    );

    public ServiceProvider Services { get; private set; } = null!;

    public RecordingEmailSender Emails => Services.GetRequiredService<RecordingEmailSender>();

    public async ValueTask InitializeAsync()
    {
        Services = await ServicesForAsync(
            await PostgresTestDatabase.NewDatabaseConnectionStringAsync()
        );

        using var scope = Services.CreateScope();
        await scope
            .ServiceProvider.GetRequiredService<ApplicationDatabaseContext>()
            .Database.MigrateAsync();
    }

    /// <summary>The Infrastructure services on a database: one per instance of the app.</summary>
    /// <param name="configure">Last changes to the services, such as replacing the clock.</param>
    public static Task<ServiceProvider> ServicesForAsync(
        string connectionString,
        Action<IServiceCollection>? configure = null
    )
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration["ConnectionStrings:cartly"] = connectionString;
        // Never connected to: emails go to RecordingEmailSender.
        builder.Configuration["ConnectionStrings:messaging"] = "amqp://messaging.invalid";
        builder.Services.AddLogging();
        builder.AddInfrastructureServices(builder.Configuration, NullLogger.Instance);

        var services = builder.Services;
        services.Replace(ServiceDescriptor.Scoped(_ => Substitute.For<IDomainEventDispatcher>()));
        // What Web provides: the web app's address, the token settings, and the
        // authentication services SignInManager is built with (it issues nothing here).
        services.AddSingleton<RecordingEmailSender>();
        services.Replace(
            ServiceDescriptor.Scoped<IEmailSender>(provider =>
                provider.GetRequiredService<RecordingEmailSender>()
            )
        );
        services.Configure<WebAppSettings>(webApp => webApp.Url = ClientUrl);
        services.Configure<MailserverConfiguration>(mail => mail.FromAddress = "noreply@app.test");
        services.Configure<JwtSettings>(jwt => jwt.SigningKey = JwtSigningKey);
        services.AddAuthentication();
        services.AddHttpContextAccessor();
        configure?.Invoke(services);
        return Task.FromResult(services.BuildServiceProvider());
    }

    public async ValueTask DisposeAsync() => await Services.DisposeAsync();
}

/// <summary>
/// ardalis's BaseEfRepoTestFixture, on Postgres: each test gets its own scope (DbContext and
/// repositories) on the class's database. Tests share that database, so they use their own data.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public abstract class BaseEfRepoTestFixture(PostgresDatabaseFixture database)
    : IClassFixture<PostgresDatabaseFixture>,
        IDisposable
{
    private readonly IServiceScope _scope = database.Services.CreateScope();

    protected IServiceProvider Services => _scope.ServiceProvider;

    protected ApplicationDatabaseContext DbContext =>
        Services.GetRequiredService<ApplicationDatabaseContext>();

    protected IRepository<T> GetRepository<T>()
        where T : class, IAggregateRoot => Services.GetRequiredService<IRepository<T>>();

    /// <summary>A second, independent scope: another request, with its own DbContext.</summary>
    protected IServiceScope NewScope() => database.Services.CreateScope();

    protected RecordingEmailSender Emails => database.Emails;

    protected static User NewUser() => User.Create(UserName.From("Ada Lovelace"));

    protected static EmailAddress NewEmail() =>
        EmailAddress.Create($"user-{Guid.NewGuid():N}@example.com");

    /// <summary>
    /// Confirms the account's email directly, as the development seed does, without a code or
    /// an email.
    /// </summary>
    protected async Task ConfirmEmailAsync(UserId userId)
    {
        var userManager = Services.GetRequiredService<UserManager<ApplicationUser>>();
        var account = await userManager.Users.SingleAsync(
            candidate => candidate.ProfileId == userId,
            TestContext.Current.CancellationToken
        );
        account.EmailConfirmed = true;
        (await userManager.UpdateAsync(account)).Succeeded.ShouldBeTrue();
    }

    public void Dispose()
    {
        _scope.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Stands in for the email queue: records each email instead of sending it, a templated one rendered by the
/// real <see cref="LiquidEmailRenderer"/>, so tests can read it and follow its links. <c>Body</c>
/// is the plain-text part.
/// </summary>
public sealed class RecordingEmailSender(
    LiquidEmailRenderer renderer,
    IOptions<MailserverConfiguration> mailserverOptions
) : IEmailSender
{
    private readonly LiquidEmailRenderer _renderer = renderer;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;

    public ConcurrentQueue<(string To, string Subject, string Body, string? Html)> Sent { get; } =
        new();

    public async Task SendAsync<TEmail>(TEmail email, CancellationToken cancellationToken)
        where TEmail : IEmail
    {
        ArgumentNullException.ThrowIfNull(email);
        var rendered = await _renderer.RenderAsync(email);
        await SendAsync(
            email.To,
            _mailserver.FromAddress,
            rendered.Subject,
            rendered.Text,
            rendered.Html,
            cancellationToken
        );
    }

    public Task SendAsync(
        string to,
        string from,
        string subject,
        string textBody,
        string? htmlBody,
        CancellationToken cancellationToken = default
    )
    {
        Sent.Enqueue((to, subject, textBody, htmlBody));
        return Task.CompletedTask;
    }

    /// <summary>The last link sent to an address, from <see cref="PostgresDatabaseFixture.ClientUrl"/>.</summary>
    public Uri LastLinkTo(string to) =>
        new(
            Sent.Last(email => email.To == to)
                .Body.Split(['\n', '\r', ' '])
                .Single(word =>
                    word.StartsWith(PostgresDatabaseFixture.ClientUrl, StringComparison.Ordinal)
                )
        );
}
