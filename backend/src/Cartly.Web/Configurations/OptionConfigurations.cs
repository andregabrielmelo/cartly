using System.Net;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure;
using Cartly.Infrastructure.Caching;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Caching;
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
            .Validate(
                mail =>
                    string.IsNullOrWhiteSpace(mail.Username)
                    == string.IsNullOrWhiteSpace(mail.Password),
                "Mailserver:Username and Mailserver:Password are set together, or not at all."
            )
            .ValidateOnStart();

        services
            .AddOptions<WebAppSettings>()
            .Bind(configuration.GetSection(WebAppSettings.SectionName))
            .Validate(
                webAppSetting =>
                    webAppSetting is not null
                    && Uri.TryCreate(webAppSetting.Url, UriKind.Absolute, out var url)
                    && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp),
                "Invalid configuration for web application."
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

        // Bearer tokens (ADR 018): the key is always required. The AppHost passes it (a random one
        // per run in Development); running the API alone, set it in user secrets.
        services
            .AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtSettings>, JwtSettingsValidator>();

        logger.LogInformation("{Project} were configured", "Options");

        return services;
    }
}
