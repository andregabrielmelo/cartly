using System.Net;
using Cartly.Infrastructure;
using Cartly.Infrastructure.Caching;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Email.Queue;
using Cartly.Infrastructure.Identity;
using Cartly.Infrastructure.Security;
using Cartly.UseCases.Caching;
using Cartly.Web.Settings;
using MailKit.Security;
using Microsoft.Extensions.Options;

namespace Cartly.Web.Configurations;

public static class OptionConfigurations
{
    public static IServiceCollection AddOptionConfigurations(
        this IServiceCollection services,
        IConfiguration configuration,
        ILogger<Program> logger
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
            // A password only ever travels over TLS: with a login, Security must make MailKit
            // require it (SslOnConnect on 465, StartTls elsewhere), so a server, or anyone in
            // between, that offers no TLS fails the send before the password goes out. Auto and
            // StartTlsWhenAvailable fall back to plain text when STARTTLS isn't offered.
            .Validate(
                mail =>
                    string.IsNullOrEmpty(mail.Username)
                    || string.IsNullOrEmpty(mail.Password)
                    || mail.Security
                        is SecureSocketOptions.SslOnConnect
                            or SecureSocketOptions.StartTls,
                "Mailserver:Security is SslOnConnect or StartTls when Mailserver:Username and Mailserver:Password are set, so the password only travels over TLS."
            )
            .ValidateOnStart();

        services
            .AddOptions<EmailQueueSettings>()
            .Bind(configuration.GetSection(EmailQueueSettings.SectionName))
            .Validate(
                queue => queue.RetryDelay > TimeSpan.Zero && queue.MaxAttempts > 0,
                "EmailQueue needs a positive RetryDelay and MaxAttempts."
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
                "WebApp:Url must be an absolute http or https URL."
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
                    && limits.InvitationPermitLimit > 0
                    && limits.GuestPermitLimit > 0
                    && limits.GuestWindow > TimeSpan.Zero,
                "RateLimiting needs positive windows and permit limits."
            )
            .ValidateOnStart();

        services
            .AddOptions<ForwardedHeadersSettings>()
            .Bind(configuration.GetSection(ForwardedHeadersSettings.SectionName))
            .Validate(
                proxies => proxies.KnownProxies.All(proxy => IPAddress.TryParse(proxy, out _)),
                "ForwardedHeaders:KnownProxies must be IP addresses."
            )
            .Validate(
                proxies => proxies.KnownNetworks.All(network => IPNetwork.TryParse(network, out _)),
                "ForwardedHeaders:KnownNetworks must be CIDR networks."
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
                            && lifetime.Expiration > TimeSpan.Zero
                            && lifetime.LocalExpiration > TimeSpan.Zero
                            && lifetime.LocalExpiration <= lifetime.Expiration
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

        // Invitation tokens are stored as their HMAC under this key (ADR 021), always required,
        // passed like the JWT key.
        services
            .AddOptions<TokenHashingSettings>()
            .Bind(configuration.GetSection(TokenHashingSettings.SectionName))
            .Validate(
                hashing => hashing.IsValid,
                $"{TokenHashingSettings.SectionName}:Key must be set, with at least {TokenHashingSettings.MinimumKeyBytes} bytes (a random value: openssl rand -base64 32)."
            )
            .ValidateOnStart();

        logger.LogInformation("{Project} were configured", "Options");

        return services;
    }
}
