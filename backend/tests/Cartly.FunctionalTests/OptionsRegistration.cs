using Cartly.Infrastructure;
using Cartly.Infrastructure.Caching;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Email.Queue;
using Cartly.Infrastructure.Identity;
using Cartly.Infrastructure.Security;
using Cartly.Web.Configurations;
using Cartly.Web.Settings;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cartly.FunctionalTests;

/// <summary>
/// The Web host's options are registered and validated before use (AGENTS.md, Configuration), so
/// dropping a registration fails here instead of silently using defaults.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class OptionsRegistration(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    public static TheoryData<Type> WebOptions() =>
        [
            typeof(MailserverConfiguration),
            typeof(EmailQueueSettings),
            typeof(WebAppSettings),
            typeof(RateLimitSettings),
            typeof(ForwardedHeadersSettings),
            typeof(CachingSettings),
            typeof(JwtSettings),
            typeof(TokenHashingSettings),
        ];

    [Theory]
    [MemberData(nameof(WebOptions))]
    public void RegistersAndValidatesTheOptions(Type options)
    {
        factory
            .Services.GetServices(typeof(IConfigureOptions<>).MakeGenericType(options))
            .ShouldNotBeEmpty();
        factory
            .Services.GetServices(typeof(IValidateOptions<>).MakeGenericType(options))
            .ShouldNotBeEmpty();
    }
}

/// <summary>
/// A missing or invalid required setting stops startup, naming the setting. No Docker, and no
/// host: the Web host's real registration (<c>AddOptionConfigurations</c>) is checked by the
/// <see cref="IStartupValidator"/> that <c>Host.StartAsync</c> runs, which validates only options
/// registered with <c>ValidateOnStart</c>. Starting a whole host per case raced with its disposal
/// on slow runners, surfacing an ObjectDisposedException instead of the validation error.
/// </summary>
public class OptionsValidationAtStartup
{
    [Theory]
    [InlineData("Mailserver:FromAddress", "", "FromAddress")]
    [InlineData("Mailserver:Username", "resend", "Mailserver:Password")]
    [InlineData("Mailserver:Password", "re_test", "Mailserver:Username")]
    [InlineData("EmailQueue:RetryDelay", "00:00:00", "EmailQueue")]
    [InlineData("EmailQueue:MaxAttempts", "0", "EmailQueue")]
    [InlineData("WebApp:Url", "", "WebApp:Url")]
    [InlineData("WebApp:Url", "/relative", "WebApp:Url")]
    [InlineData("RateLimiting:AuthenticationPermitLimit", "0", "RateLimiting")]
    [InlineData("ForwardedHeaders:KnownProxies:0", "not-an-address", "KnownProxies")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "not-a-network", "KnownNetworks")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "172.30.0.1", "KnownNetworks")]
    [InlineData("Caching:LocalExpiration", "00:00:00", "Caching")]
    [InlineData("Caching:LocalExpiration", "00:20:00", "Caching")]
    [InlineData("Caching:Profiles:Short:LocalExpiration", "00:00:00", "Caching:Profiles")]
    [InlineData("Caching:Profiles:Short:LocalExpiration", "00:02:00", "Caching:Profiles")]
    [InlineData("Authentication:Jwt:SigningKey", "", "Authentication:Jwt:SigningKey")]
    [InlineData("Authentication:Jwt:SigningKey", "too-short", "Authentication:Jwt:SigningKey")]
    [InlineData("Authentication:Jwt:TokenLifetimeMinutes", "0", "TokenLifetimeMinutes")]
    [InlineData("TokenHashing:Key", "", "TokenHashing:Key")]
    [InlineData("TokenHashing:Key", "too-short", "TokenHashing:Key")]
    public void FailsGivenAnInvalidSetting(string key, string value, string named)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    // Valid values for the required settings, so only the one under test fails.
                    ["Mailserver:FromAddress"] = "noreply@app.test",
                    ["WebApp:Url"] = CustomWebApplicationFactory<Program>.ClientUrl,
                    ["Authentication:Jwt:SigningKey"] =
                        CustomWebApplicationFactory<Program>.JwtSigningKey,
                    ["TokenHashing:Key"] = CustomWebApplicationFactory<Program>.TokenHashingKey,
                    [key] = value,
                }
            )
            .Build();
        using var provider = Register(configuration, Environments.Production);

        var exception = Should.Throw<OptionsValidationException>(() =>
            provider.GetRequiredService<IStartupValidator>().Validate()
        );

        exception.Message.ShouldContain(named);
    }

    [Theory]
    [InlineData(SecureSocketOptions.Auto)]
    [InlineData(SecureSocketOptions.None)]
    [InlineData(SecureSocketOptions.StartTlsWhenAvailable)]
    public void FailsGivenALoginWithoutRequiredTls(SecureSocketOptions security)
    {
        // These fall back to plain text when the server (or anyone in between) offers no TLS.
        using var provider = Register(WithLogin(security), Environments.Production);

        Should
            .Throw<OptionsValidationException>(() =>
                provider.GetRequiredService<IStartupValidator>().Validate()
            )
            .Message.ShouldContain("Mailserver:Security");
    }

    [Theory]
    [InlineData(SecureSocketOptions.SslOnConnect)]
    [InlineData(SecureSocketOptions.StartTls)]
    public void PassesGivenALoginOverRequiredTls(SecureSocketOptions security)
    {
        using var provider = Register(WithLogin(security), Environments.Production);

        Should.NotThrow(() => provider.GetRequiredService<IStartupValidator>().Validate());
    }

    [Theory]
    [InlineData(SecureSocketOptions.Auto)]
    [InlineData(SecureSocketOptions.None)]
    [InlineData(SecureSocketOptions.StartTlsWhenAvailable)]
    public void PassesGivenNoLoginOverAnySecurity(SecureSocketOptions security)
    {
        // Without a login no password travels, so any mode starts (Mailpit in Development).
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Mailserver:FromAddress"] = "noreply@app.test",
                    ["Mailserver:Security"] = security.ToString(),
                    ["WebApp:Url"] = CustomWebApplicationFactory<Program>.ClientUrl,
                    ["Authentication:Jwt:SigningKey"] =
                        CustomWebApplicationFactory<Program>.JwtSigningKey,
                    ["TokenHashing:Key"] = CustomWebApplicationFactory<Program>.TokenHashingKey,
                }
            )
            .Build();
        using var provider = Register(configuration, Environments.Production);

        Should.NotThrow(() => provider.GetRequiredService<IStartupValidator>().Validate());
    }

    [Fact]
    public void PassesGivenValidSettings()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Mailserver:FromAddress"] = "noreply@app.test",
                    ["WebApp:Url"] = CustomWebApplicationFactory<Program>.ClientUrl,
                    ["Authentication:Jwt:SigningKey"] =
                        CustomWebApplicationFactory<Program>.JwtSigningKey,
                    ["TokenHashing:Key"] = CustomWebApplicationFactory<Program>.TokenHashingKey,
                }
            )
            .Build();
        using var provider = Register(configuration, Environments.Production);

        Should.NotThrow(() => provider.GetRequiredService<IStartupValidator>().Validate());
    }

    [Fact]
    public void RequiresASigningKeyInDevelopmentToo()
    {
        // The API makes up no key of its own: in Development the AppHost passes a random one.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Mailserver:FromAddress"] = "noreply@app.test",
                    ["WebApp:Url"] = CustomWebApplicationFactory<Program>.ClientUrl,
                    ["TokenHashing:Key"] = CustomWebApplicationFactory<Program>.TokenHashingKey,
                }
            )
            .Build();
        using var provider = Register(configuration, Environments.Development);

        Should
            .Throw<OptionsValidationException>(() =>
                provider.GetRequiredService<IStartupValidator>().Validate()
            )
            .Message.ShouldContain("Authentication:Jwt:SigningKey");
    }

    /// <summary>Valid required settings plus an SMTP login secured by <paramref name="security"/>.</summary>
    private static IConfiguration WithLogin(SecureSocketOptions security) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Mailserver:FromAddress"] = "noreply@app.test",
                    ["Mailserver:Username"] = "resend",
                    ["Mailserver:Password"] = "re_test",
                    ["Mailserver:Security"] = security.ToString(),
                    ["WebApp:Url"] = CustomWebApplicationFactory<Program>.ClientUrl,
                    ["Authentication:Jwt:SigningKey"] =
                        CustomWebApplicationFactory<Program>.JwtSigningKey,
                    ["TokenHashing:Key"] = CustomWebApplicationFactory<Program>.TokenHashingKey,
                }
            )
            .Build();

    /// <summary>The Web host's option registrations, in <paramref name="environment"/>.</summary>
    private static ServiceProvider Register(IConfiguration configuration, string environment) =>
        new ServiceCollection()
            .AddSingleton<IHostEnvironment>(
                new HostingEnvironment { EnvironmentName = environment }
            )
            .AddOptionConfigurations(configuration, NullLogger<Program>.Instance)
            .BuildServiceProvider();
}
