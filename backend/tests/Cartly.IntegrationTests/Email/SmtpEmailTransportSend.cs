using System.Text.Json;
using Cartly.Infrastructure.Email;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MailKit.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartly.IntegrationTests.Email;

/// <summary>
/// The SMTP transport against a real Mailpit (Testcontainers): mail goes through without a login,
/// and with one, secured as startup validation requires (<c>Mailserver:Security</c> SslOnConnect
/// or StartTls, <c>OptionsValidationAtStartup</c>), it refuses to send the password where the
/// server offers no TLS. An HTML body goes with its plain-text alternative.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class SmtpEmailTransportSend
{
    private const string MailpitImage = "docker.io/axllent/mailpit:v1.31.2";
    private const int SmtpPort = 1025;
    private const int HttpPort = 8025;

    [Fact]
    public async Task DeliversWithoutALogin()
    {
        await using var mailpit = await StartMailpitAsync();
        var sender = SenderFor(mailpit, username: null, password: null, SecureSocketOptions.Auto);

        await sender.SendAsync(Message("Body", null), TestContext.Current.CancellationToken);

        (await SubjectsInAsync(mailpit)).ShouldBe(["Hello"]);
    }

    [Fact]
    public async Task SendsTheHtmlBodyWithThePlainTextAlternative()
    {
        await using var mailpit = await StartMailpitAsync();
        var sender = SenderFor(mailpit, username: null, password: null, SecureSocketOptions.Auto);

        await sender.SendAsync(
            Message("Plain body", "<p>HTML body</p>"),
            TestContext.Current.CancellationToken
        );

        using var http = MailpitApi(mailpit);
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
        await using var mailpit = await StartMailpitAsync(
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
            sender.SendAsync(Message("Body", null), TestContext.Current.CancellationToken)
        );

        (await SubjectsInAsync(mailpit)).ShouldBeEmpty();
    }

    private static async Task<IContainer> StartMailpitAsync(
        params (string Name, string Value)[] environment
    )
    {
        var builder = new ContainerBuilder(MailpitImage)
            .WithPortBinding(SmtpPort, assignRandomHostPort: true)
            .WithPortBinding(HttpPort, assignRandomHostPort: true)
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(request =>
                        request.ForPath("/livez").ForPort(HttpPort)
                    )
            );
        foreach (var (name, value) in environment)
        {
            builder = builder.WithEnvironment(name, value);
        }
        var container = builder.Build();
        await container.StartAsync(TestContext.Current.CancellationToken);
        return container;
    }

    private static MimeMessage Message(string textBody, string? htmlBody)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse("noreply@app.test"));
        message.To.Add(MailboxAddress.Parse("bea@example.com"));
        message.Subject = "Hello";
        message.Body = new BodyBuilder { TextBody = textBody, HtmlBody = htmlBody }.ToMessageBody();
        return message;
    }

    private static SmtpEmailTransport SenderFor(
        IContainer mailpit,
        string? username,
        string? password,
        SecureSocketOptions security
    ) =>
        new(
            NullLogger<SmtpEmailTransport>.Instance,
            Options.Create(
                new MailserverConfiguration
                {
                    Hostname = mailpit.Hostname,
                    Port = mailpit.GetMappedPublicPort(SmtpPort),
                    FromAddress = "noreply@app.test",
                    Username = username,
                    Password = password,
                    Security = security,
                }
            )
        );

    private static HttpClient MailpitApi(IContainer mailpit) =>
        new()
        {
            BaseAddress = new Uri(
                $"http://{mailpit.Hostname}:{mailpit.GetMappedPublicPort(HttpPort)}"
            ),
        };

    private static async Task<IReadOnlyList<string>> SubjectsInAsync(IContainer mailpit)
    {
        using var http = MailpitApi(mailpit);
        var page = await http.GetFromJsonAsync<JsonElement>(
            "/api/v1/messages",
            TestContext.Current.CancellationToken
        );
        return
        [
            .. page.GetProperty("messages")
                .EnumerateArray()
                .Select(message => message.GetProperty("Subject").GetString() ?? string.Empty),
        ];
    }
}
