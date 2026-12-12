using Cartly.Core.Interfaces;
using MimeKit;

namespace Cartly.Infrastructure.Email;

/// <summary>Builds the MIME message and hands it to the <see cref="IEmailTransport"/>.</summary>
public sealed class MimeKitEmailSender(IEmailTransport transport) : IEmailSender
{
    private readonly IEmailTransport _transport = transport;

    public Task SendAsync(
        string to,
        string from,
        string subject,
        string textBody,
        string? htmlBody,
        CancellationToken cancellationToken = default
    )
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        // With an HTML body, multipart/alternative: clients show the richest part they can.
        message.Body = new BodyBuilder { TextBody = textBody, HtmlBody = htmlBody }.ToMessageBody();
        return _transport.SendAsync(message, cancellationToken);
    }
}
