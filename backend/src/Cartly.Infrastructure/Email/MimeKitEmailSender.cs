using Cartly.Core.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartly.Infrastructure.Email;

public sealed class MimeKitEmailSender(
    ILoggerAdapter<MimeKitEmailSender> logger,
    IOptions<MailserverConfiguration> mailserverOptions
) : IEmailSender
{
    private readonly ILoggerAdapter<MimeKitEmailSender> _logger = logger;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;

    public async Task SendAsync(
        string to,
        string from,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        using var client = new SmtpClient();
        await client.ConnectAsync(
            _mailserver.Hostname,
            _mailserver.Port,
            SocketOptionsFor(_mailserver),
            cancellationToken
        );
        var username = _mailserver.Username;
        var password = _mailserver.Password;
        if (!string.IsNullOrEmpty(username) && !string.IsNullOrEmpty(password))
        {
            await client.AuthenticateAsync(username, password, cancellationToken);
        }
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);

        // Addresses are personal data - log the subject, not who it went to or came from.
        _logger.LogInformation("Sent email '{Subject}' via {Host}", subject, _mailserver.Hostname);
    }

    /// <summary>
    /// How the connection is secured. A password only ever travels over TLS: on port 465 from the
    /// first byte (<c>SslOnConnect</c>), on any other port through STARTTLS, which is required
    /// (<c>StartTls</c>), so a server, or anyone in between, that doesn't offer it fails the send
    /// before the password goes out. Without a login (Mailpit), MailKit picks (<c>Auto</c>).
    /// </summary>
    public static SecureSocketOptions SocketOptionsFor(MailserverConfiguration mailserver)
    {
        ArgumentNullException.ThrowIfNull(mailserver);
        if (!mailserver.HasCredentials)
        {
            return SecureSocketOptions.Auto;
        }
        return mailserver.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;
    }
}
