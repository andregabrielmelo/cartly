using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Email.Templates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// The application's one email sender (ADR 039): finds the email's <see cref="IEmailTemplate{TEmail}"/>,
/// renders its Liquid files, builds the message from <c>Mailserver:FromAddress</c> and hands it
/// to the <see cref="IEmailTransport"/>.
/// </summary>
public sealed class EmailSender(
    IServiceProvider services,
    LiquidEmailRenderer renderer,
    IEmailTransport transport,
    IOptions<MailserverConfiguration> mailserverOptions,
    ILogger<EmailSender> logger
) : IEmailSender
{
    private readonly IServiceProvider _services = services;
    private readonly LiquidEmailRenderer _renderer = renderer;
    private readonly IEmailTransport _transport = transport;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;
    private readonly ILogger<EmailSender> _logger = logger;

    public async Task SendAsync<TEmail>(TEmail email, CancellationToken cancellationToken)
        where TEmail : IEmail
    {
        ArgumentNullException.ThrowIfNull(email);
        // A generic method can't take its template through the constructor.
        var template = _services.GetRequiredService<IEmailTemplate<TEmail>>();
        var rendered = await _renderer.RenderAsync(template.Name, email, template.Values(email));

        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(_mailserver.FromAddress));
        message.To.Add(MailboxAddress.Parse(email.To));
        message.Subject = rendered.Subject;
        // Both bodies make multipart/alternative: clients show the richest part they can.
        message.Body = new BodyBuilder
        {
            TextBody = rendered.Text,
            HtmlBody = rendered.Html,
        }.ToMessageBody();

        await _transport.SendAsync(message, cancellationToken);

        // The kind of email only: its subject, address, links and codes are personal or secret.
        _logger.LogInformation("Sent the {Email} email", template.Name);
    }
}
