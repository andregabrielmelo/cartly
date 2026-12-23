using System.Text.Json;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Email.Queue;
using MailKit.Security;
using Microsoft.Extensions.Options;

namespace Cartly.IntegrationTests.Email;

/// <summary>
/// The SMTP sender against a real Mailpit (Testcontainers): mail goes through without a login,
/// and with one, secured as startup validation requires (<c>Mailserver:Security</c> SslOnConnect
/// or StartTls, <c>OptionsValidationAtStartup</c>), it refuses to send the password where the
/// server offers no TLS. An HTML body goes with its plain-text alternative.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class SmtpEmailSenderSend
{
    [Fact]
    public async Task DeliversWithoutALogin()
    {
        await using var mailpit = await Mailpit.StartAsync();
        var sender = SenderFor(mailpit, username: null, password: null, SecureSocketOptions.Auto);

        await sender.SendAsync(
            new QueuedEmail("bea@example.com", "noreply@app.test", "Hello", "Body", null),
            TestContext.Current.CancellationToken
        );

        (await mailpit.SubjectsAsync()).ShouldBe(["Hello"]);
    }

    [Fact]
    public async Task SendsTheHtmlBodyWithThePlainTextAlternative()
    {
        await using var mailpit = await Mailpit.StartAsync();
        var sender = SenderFor(mailpit, username: null, password: null, SecureSocketOptions.Auto);

        await sender.SendAsync(
            new QueuedEmail(
                "bea@example.com",
                "noreply@app.test",
                "Hello",
                "Plain body",
                "<p>HTML body</p>"
            ),
            TestContext.Current.CancellationToken
        );

        using var http = mailpit.Api();
        var message = await http.GetFromJsonAsync<JsonElement>(
            "/api/v1/message/latest",
            TestContext.Current.CancellationToken
        );
        message.GetProperty("Text").GetString()!.Trim().ShouldBe("Plain body");
        message.GetProperty("HTML").GetString()!.ShouldContain("<p>HTML body</p>");
    }

    [Fact]
    public async Task NeverSendsThePasswordWithoutTls()
    {
        // Mailpit asks for a login and offers no TLS, as a stripped STARTTLS would look.
        await using var mailpit = await Mailpit.StartAsync(
            ("MP_SMTP_AUTH", "resend:re_test"),
            ("MP_SMTP_AUTH_ALLOW_INSECURE", "true")
        );
        var sender = SenderFor(
            mailpit,
            username: "resend",
            password: "re_test",
            SecureSocketOptions.StartTls
        );

        await Should.ThrowAsync<NotSupportedException>(() =>
            sender.SendAsync(
                new QueuedEmail("bea@example.com", "noreply@app.test", "Hello", "Body", null),
                TestContext.Current.CancellationToken
            )
        );

        (await mailpit.SubjectsAsync()).ShouldBeEmpty();
    }

    private static SmtpEmailSender SenderFor(
        Mailpit mailpit,
        string? username,
        string? password,
        SecureSocketOptions security
    ) =>
        new(
            Options.Create(
                new MailserverConfiguration
                {
                    Hostname = mailpit.Hostname,
                    Port = mailpit.SmtpPort,
                    FromAddress = "noreply@app.test",
                    Username = username,
                    Password = password,
                    Security = security,
                }
            )
        );
}
