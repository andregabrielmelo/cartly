using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// Delivers messages over SMTP with MailKit, to the <c>Mailserver</c> host (Mailpit locally),
/// logging in when <c>Mailserver:Username</c> and <c>Password</c> are set. Startup validation makes
/// sure a login only ever travels over TLS.
/// </summary>
public sealed class SmtpEmailTransport(
    ILogger<SmtpEmailTransport> logger,
    IOptions<MailserverConfiguration> mailserverOptions
) : IEmailTransport
{
    private readonly ILogger<SmtpEmailTransport> _logger = logger;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;

    public async Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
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

        // Addresses and subjects are personal data (an invitation's subject names people).
        _logger.LogInformation("Delivered an email via {Host}", _mailserver.Hostname);
    }
}
