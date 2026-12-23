using System.Security.Claims;
using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Caching;
using Cartly.Infrastructure.Data;
using Cartly.Infrastructure.Data.Interceptors;
using Cartly.Infrastructure.Data.Queries;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Email.Queue;
using Cartly.Infrastructure.Email.Templates;
using Cartly.Infrastructure.Email.Templates.EmailConfirmation;
using Cartly.Infrastructure.Email.Templates.Invitation;
using Cartly.Infrastructure.Email.Templates.PasswordReset;
using Cartly.Infrastructure.Identity;
using Cartly.Infrastructure.Jobs;
using Cartly.Infrastructure.Security;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.ShoppingLists.List;
using Cartly.UseCases.Users.List;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

namespace Cartly.Infrastructure;

public static class InfrastructureServiceExtensions
{
    // The default authentication scheme, which picks the session cookie or a bearer token per
    // request (ADR 018).
    private const string SessionOrBearerScheme = "SessionOrBearer";

    // Tolerated clock difference between a bearer token's issuer and this server.
    private static readonly TimeSpan BearerClockSkew = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Registers <see cref="ApplicationDatabaseContext"/> on the <c>cartly</c> connection string:
    /// Npgsql with snake_case names, the save interceptors registered in the container, and
    /// Aspire's client integration. Shared by the API and the migration service, so both build the
    /// same model.
    /// </summary>
    public static IHostApplicationBuilder AddApplicationDatabase(
        this IHostApplicationBuilder builder,
        IConfigurationManager config
    )
    {
        // Set by the AppHost (WithReference) in development, and by the environment elsewhere.
        var connectionString = Guard.Against.NullOrEmpty(
            config.GetConnectionString("cartly"),
            "ConnectionStrings:cartly"
        );

        builder.Services.AddDbContext<ApplicationDatabaseContext>(
            (provider, options) =>
            {
                // Use PostgreSQL as the database provider
                options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();

                // Post-commit domain event dispatch.
                options.AddInterceptors(provider.GetServices<ISaveChangesInterceptor>());

                options.ConfigureWarnings(warnings =>
                    warnings.Log(RelationalEventId.PendingModelChangesWarning)
                );
            }
        );

        // Aspire's client integration: health check, logging, traces and metrics for the context,
        // and a retrying execution strategy (code that opens its own transaction runs it inside one).
        builder.EnrichNpgsqlDbContext<ApplicationDatabaseContext>();

        return builder;
    }

    /// <summary>
    /// Registers the Infrastructure services. <paramref name="logger"/> is the caller's startup
    /// logger, written before the host exists.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(
        this IHostApplicationBuilder builder,
        IConfigurationManager config,
        ILogger logger
    )
    {
        // Before saving: timestamps and aggregate versions (ADR 024). After: events.
        builder.Services.AddScoped<ISaveChangesInterceptor, TimestampInterceptor>();
        builder.Services.AddScoped<ISaveChangesInterceptor, OptimisticLockInterceptor>();
        builder.Services.AddScoped<ISaveChangesInterceptor, EventDispatchInterceptor>();
        builder.Services.AddScoped<IDomainEventDispatcher, MediatorDomainEventDispatcher>();

        builder.AddApplicationDatabase(config);

        builder
            .Services.AddScoped(typeof(IRepository<>), typeof(EntityFrameworkRepository<>))
            .AddScoped<IListUsersQueryService, ListUsersQueryService>()
            .AddScoped<IListShoppingListsQueryService, ListShoppingListsQueryService>();

        // Deletes guest accounts once they expire (ADR 048).
        builder.Services.AddHostedService<DeleteExpiredGuestsJob>();

        // HybridCache, with Redis (the "cache" connection string) as its L2 (ADR 017)
        builder.AddRedisDistributedCache(
            "cache",
            settings => settings.DisableHealthChecks = true,
            options => options.BacklogPolicy = BacklogPolicy.FailFast
        );

        builder.Services.AddHybridCache();
        builder
            .Services.AddOptions<HybridCacheOptions>()
            .Configure<IOptions<CachingSettings>>(
                (options, settings) =>
                    options.DefaultEntryOptions = new HybridCacheEntryOptions
                    {
                        Expiration = settings.Value.Expiration,
                        LocalCacheExpiration = settings.Value.LocalExpiration,
                    }
            );

        logger.LogInformation("{Project} were configured", "HybridCache with Redis");

        // Confirmation and reset codes are protected with Data Protection's keys
        builder
            .Services.AddDataProtection()
            .SetApplicationName("Cartly")
            .PersistKeysToDbContext<ApplicationDatabaseContext>();

        // ASP.NET Core Identity for accounts (ADR 013) and sessions (ADR 015)
        builder
            .Services.AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // The user name is the email, which EmailAddress has already validated.
                options.User.AllowedUserNameCharacters = string.Empty;
                options.SignIn.RequireConfirmedEmail = true;

                // Length only, no composition rules (NIST SP 800-63B).
                options.Password.RequiredLength = PasswordConstants.MinLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddEntityFrameworkStores<ApplicationDatabaseContext>()
            .AddClaimsPrincipalFactory<ApplicationClaimsPrincipalFactory>()
            .AddDefaultTokenProviders();

        // The session cookie, set for an API: Identity's defaults otherwise.
        builder.Services.ConfigureApplicationCookie(options =>
        {
            // Never sent on a cross-site request; with no CORS, this is the CSRF defense (ADR 015).
            options.Cookie.SameSite = SameSiteMode.Strict;
            // Every request is HTTPS, development included (ADR 016).
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            // The whole site, not the forwarded PathBase (/api behind a proxy), which would be the
            // default: a session cookie set before the API trusted the prefix has path /, and a
            // second one at /api would shadow it, so signing out would leave the first behind.
            options.Cookie.Path = "/";
            // An API answers 401 and 403; it doesn't redirect to a login page.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        // Bearer tokens for non-browser clients, next to the cookie (ADR 018).
        builder
            .Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = SessionOrBearerScheme;
                options.DefaultChallengeScheme = SessionOrBearerScheme;
                options.DefaultForbidScheme = SessionOrBearerScheme;
            })
            .AddPolicyScheme(SessionOrBearerScheme, "Session cookie or bearer token", options =>
                options.ForwardDefaultSelector = context =>
                    context.Request.Headers.Authorization.ToString() is var header
                    && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                        ? JwtBearerDefaults.AuthenticationScheme
                        : IdentityConstants.ApplicationScheme
            )
            .AddJwtBearer();
        builder
            .Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtSettings>, TimeProvider>(
                (options, jwtSettings, time) =>
                {
                    // Keep the claim types as the claims factory wrote them (user_id, permissions,
                    // and Identity's name and role), so a token's user reads like a session's.
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = jwtSettings.Value.Issuer,
                        ValidAudience = jwtSettings.Value.Audience,
                        IssuerSigningKey = jwtSettings.Value.SecurityKey(),
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        RequireExpirationTime = true,
                        // Checked against TimeProvider, as the session cookie is.
                        LifetimeValidator = (notBefore, expires, _, _) =>
                        {
                            var now = time.GetUtcNow().UtcDateTime;
                            return (notBefore is null || notBefore <= now + BearerClockSkew)
                                && expires is not null
                                && expires > now - BearerClockSkew;
                        },
                        NameClaimType = ClaimTypes.Name,
                        RoleClaimType = ClaimTypes.Role,
                        // Web's antiforgery check tells a bearer request apart by this.
                        AuthenticationType = JwtBearerDefaults.AuthenticationScheme,
                    };
                }
            );

        // Emails wait in RabbitMQ (the "messaging" connection string) and are sent from there
        // (ADR 049). EmailQueue opens the connection, on first use, so the client's own connection
        // and health check stay off: the API starts and serves while RabbitMQ is down.
        Guard.Against.NullOrEmpty(
            config.GetConnectionString("messaging"),
            "ConnectionStrings:messaging"
        );
        builder.AddRabbitMQClient(
            "messaging",
            settings =>
            {
                settings.DisableHealthChecks = true;
                settings.DisableAutoActivation = true;
            },
            factory =>
            {
                // EmailQueue connects again itself.
                factory.AutomaticRecoveryEnabled = false;
                factory.RequestedConnectionTimeout = TimeSpan.FromSeconds(5);
            }
        );
        builder.Services.AddSingleton<EmailQueue>().AddHostedService<EmailQueueConsumer>();

        builder
            .Services.AddSingleton<LiquidEmailRenderer>()
            .AddSingleton<SmtpEmailSender>()
            .AddScoped<IEmailSender, QueuedEmailSender>()
            .AddSingleton<IEmailTemplate<EmailConfirmationEmail>, EmailConfirmationEmailTemplate>()
            .AddSingleton<IEmailTemplate<PasswordResetEmail>, PasswordResetEmailTemplate>()
            .AddSingleton<IEmailTemplate<InvitationEmail>, InvitationEmailTemplate>()
            .AddTransient<IIdentityService, IdentityService>()
            .AddTransient<ITokenClaimsService, IdentityTokenClaimService>()
            .AddSingleton<ITokenHasher, HmacTokenHasher>();

        logger.LogInformation("{Project} services registered", "Infrastructure");

        return builder.Services;
    }
}
