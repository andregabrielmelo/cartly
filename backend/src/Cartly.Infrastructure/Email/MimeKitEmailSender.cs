using Cartly.Core.Interfaces;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// Sends email over SMTP with MailKit, to the <c>Mailserver</c> host (Mailpit locally), logging in
/// when <c>Mailserver:Username</c> and <c>Password</c> are set; startup validation makes sure a
/// login only ever travels over TLS. A templated email is rendered by
/// <see cref="LiquidEmailRenderer"/> and sent from <c>Mailserver:FromAddress</c> (ADR 040).
/// </summary>
public sealed class MimeKitEmailSender(
    ILogger<MimeKitEmailSender> logger,
    IOptions<MailserverConfiguration> mailserverOptions,
    LiquidEmailRenderer renderer
) : IEmailSender
{
    private readonly ILogger<MimeKitEmailSender> _logger = logger;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;
    private readonly LiquidEmailRenderer _renderer = renderer;

    public async Task SendAsync<TEmail>(TEmail email, CancellationToken cancellationToken)
        where TEmail : IEmail
    {
        ArgumentNullException.ThrowIfNull(email);
        var rendered = await _renderer.RenderAsync(email);
        await DeliverAsync(
            email.To,
            _mailserver.FromAddress,
            rendered.Subject,
            rendered.Text,
            rendered.Html,
            cancellationToken
        );

        // The kind of email only: its subject, address, links and codes are personal or secret.
        _logger.LogInformation(
            "Sent the {Email} email via {Host}",
            typeof(TEmail).Name,
            _mailserver.Hostname
        );
    }

    public async Task SendAsync(
        string to,
        string from,
        string subject,
        string textBody,
        string? htmlBody,
        CancellationToken cancellationToken = default
    )
    {
        await DeliverAsync(to, from, subject, textBody, htmlBody, cancellationToken);

        // Addresses and subjects are personal data (an invitation's subject names people).
        _logger.LogInformation("Sent an email via {Host}", _mailserver.Hostname);
    }

    private async Task DeliverAsync(
        string to,
        string from,
        string subject,
        string textBody,
        string? htmlBody,
        CancellationToken cancellationToken
    )
    {
        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        // With an HTML body, multipart/alternative: clients show the richest part they can.
        message.Body = new BodyBuilder { TextBody = textBody, HtmlBody = htmlBody }.ToMessageBody();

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
