using Cartly.Core.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Email.Queue;

/// <summary>
/// The application's <see cref="IEmailSender"/>: renders the email (<see cref="LiquidEmailRenderer"/>)
/// and puts it in RabbitMQ, so a request never waits for SMTP. <see cref="EmailQueueConsumer"/>
/// sends it from there, and tries again when that fails (ADR 049).
/// </summary>
public sealed class QueuedEmailSender(
    ILogger<QueuedEmailSender> logger,
    IOptions<MailserverConfiguration> mailserverOptions,
    LiquidEmailRenderer renderer,
    EmailQueue queue
) : IEmailSender
{
    private readonly ILogger<QueuedEmailSender> _logger = logger;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;
    private readonly LiquidEmailRenderer _renderer = renderer;
    private readonly EmailQueue _queue = queue;

    public async Task SendAsync<TEmail>(TEmail email, CancellationToken cancellationToken)
        where TEmail : IEmail
    {
        ArgumentNullException.ThrowIfNull(email);
        var rendered = await _renderer.RenderAsync(email);
        var id = await _queue.AddAsync(
            new QueuedEmail(
                email.To,
                _mailserver.FromAddress,
                rendered.Subject,
                rendered.Text,
                rendered.Html
            ),
            cancellationToken
        );

        // The kind of email only: its subject, address, links and codes are personal or secret.
        _logger.LogInformation("Queued the {Email} email {EmailId}", typeof(TEmail).Name, id);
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
        var id = await _queue.AddAsync(
            new QueuedEmail(to, from, subject, textBody, htmlBody),
            cancellationToken
        );

        // Addresses and subjects are personal data (an invitation's subject names people).
        _logger.LogInformation("Queued an email {EmailId}", id);
    }
}
