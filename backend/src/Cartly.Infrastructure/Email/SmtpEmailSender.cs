using Cartly.Infrastructure.Email.Queue;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// Sends a rendered email over SMTP with MailKit, to the <c>Mailserver</c> host (Mailpit locally),
/// logging in when <c>Mailserver:Username</c> and <c>Password</c> are set; startup validation makes
/// sure a login only ever travels over TLS. <see cref="EmailQueueConsumer"/> is its one caller: the
/// rest of the application sends through <c>IEmailSender</c>, which queues (ADR 049).
/// </summary>
public sealed class SmtpEmailSender(IOptions<MailserverConfiguration> mailserverOptions)
{
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;

    public async Task SendAsync(QueuedEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(email.From));
        message.To.Add(MailboxAddress.Parse(email.To));
        message.Subject = email.Subject;
        // With an HTML body, multipart/alternative: clients show the richest part they can.
        message.Body = new BodyBuilder
        {
            TextBody = email.TextBody,
            HtmlBody = email.HtmlBody,
        }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(
            _mailserver.Hostname,
            _mailserver.Port,
            _mailserver.Security,
            cancellationToken
        );

        if (
            !string.IsNullOrEmpty(_mailserver.Username)
            && !string.IsNullOrEmpty(_mailserver.Password)
        )
        {
            await client.AuthenticateAsync(
                _mailserver.Username,
                _mailserver.Password,
                cancellationToken
            );
        }

        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }
}
