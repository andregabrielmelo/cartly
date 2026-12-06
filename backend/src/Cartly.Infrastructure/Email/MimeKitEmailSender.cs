using Cartly.Core.Interfaces;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartly.Infrastructure.Email;

public sealed class MimeKitEmailSender(
    ILogger<MimeKitEmailSender> logger,
    IOptions<MailserverConfiguration> mailserverOptions
) : IEmailSender
{
    private readonly ILogger<MimeKitEmailSender> _logger = logger;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;

    public async Task SendAsync(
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

        var sendRequest = new SendRequest(message);

        using var client = new SmtpClient();
        await client.ConnectAsync(
            _mailserver.Hostname,
            _mailserver.Port,
            _mailserver.Security,
            cancellationToken
        );

        // If the server requires authentication, authenticate with the provided credentials.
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

        await client.SendAsync(sendRequest, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);

        // Addresses are personal data - log the subject, not who it went to or came from.
        _logger.LogInformation("Sent email '{Subject}' via {Host}", subject, _mailserver.Hostname);
    }
}
