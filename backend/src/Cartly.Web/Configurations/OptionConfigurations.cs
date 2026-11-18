using System.Net;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Caching;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Caching;
using Cartly.UseCases.ShoppingLists;
using Cartly.Web.Settings;
using Microsoft.Extensions.Options;

namespace Cartly.Web.Configurations;

public static class OptionConfigurations
{
    public static IServiceCollection AddOptionConfigurations(
        this IServiceCollection services,
        IConfiguration configuration,
        ILoggerAdapter<Program> logger
    )
    {
        services
            .AddOptions<MailserverConfiguration>()
            .Bind(configuration.GetSection(MailserverConfiguration.SectionName))
            .Validate(
                mail =>
                    !string.IsNullOrWhiteSpace(mail.Hostname)
                    && mail.Port is > 0 and <= 65535
                    && System.Net.Mail.MailAddress.TryCreate(mail.FromAddress, out _),
                "Mailserver needs a Hostname, a Port between 1 and 65535, and a FromAddress."
            )
            .ValidateOnStart();

        services
            .AddOptions<AccountLinkSettings>()
            .Bind(configuration.GetSection(AccountLinkSettings.SectionName))
            .Validate(
                links =>
                    Uri.TryCreate(links.ClientUrl, UriKind.Absolute, out var url)
                    && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp),
                "AccountLinks:ClientUrl must be the web app's absolute http(s) URL."
            )
            .Validate(
                links =>
                    links.ConfirmEmailPath.StartsWith('/')
                    && links.ResetPasswordPath.StartsWith('/')
                    && links.InvitePath.StartsWith('/'),
                "AccountLinks paths must start with '/'."
            )
            .ValidateOnStart();

        services
            .AddOptions<ShoppingListSettings>()
            .Bind(configuration.GetSection(ShoppingListSettings.SectionName))
            .Validate(
                ShoppingListSettings.IsValid,
                "ShoppingLists:DefaultCurrency must be a currency Cartly supports (BRL, USD or EUR)."
            )
            .ValidateOnStart();

        services
            .AddOptions<RateLimitSettings>()
            .Bind(configuration.GetSection(RateLimitSettings.SectionName))
            .Validate(
                limits =>
                    limits.Window > TimeSpan.Zero
                    && limits.AuthenticatedPermitLimit > 0
                    && limits.AnonymousPermitLimit > 0
                    && limits.AuthenticationPermitLimit > 0
                    && limits.InvitationPermitLimit > 0,
                "RateLimiting needs a positive Window and permit limits."
            )
            .ValidateOnStart();

        services
            .AddOptions<ForwardedHeadersSettings>()
            .Bind(configuration.GetSection(ForwardedHeadersSettings.SectionName))
            .Validate(
                proxies => proxies.KnownProxies.All(proxy => IPAddress.TryParse(proxy, out _)),
                "ForwardedHeaders:KnownProxies must be IP addresses."
            )
            .ValidateOnStart();

        services
            .AddOptions<CachingSettings>()
            .Bind(configuration.GetSection(CachingSettings.SectionName))
            .Validate(
                caching =>
                    caching.Expiration > TimeSpan.Zero
                    && caching.LocalExpiration > TimeSpan.Zero
                    && caching.LocalExpiration <= caching.Expiration,
                "Caching needs a positive Expiration and a LocalExpiration no longer than it."
            )
            .Validate(
                caching =>
                    CacheProfile
                        .List.Where(profile => profile != CacheProfile.None)
                        .All(profile =>
                            caching.Profiles.TryGetValue(profile.Name, out var lifetime)
                            && lifetime.IsValid
                        ),
                $"Caching:Profiles needs every cache profile ({string.Join(", ", CacheProfile.List.Where(profile => profile != CacheProfile.None).Select(profile => profile.Name))}) with a positive Expiration and a LocalExpiration no longer than it."
            )
            .ValidateOnStart();

        // Bearer tokens (ADR 018): the key is required outside Development, where a random one is
        // made up per process when none is set.
        services
            .AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtSettings>, JwtSettingsValidator>();
        services.AddSingleton<IPostConfigureOptions<JwtSettings>, DevelopmentJwtSigningKey>();

        logger.LogInformation("{Project} were configured", "Options");

        return services;
    }
}
