using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Email.Templates;
using Cartly.UseCases.Interfaces;
using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// The emails use cases ask for (<see cref="IEmailNotificationService"/>): builds each link from
/// <c>WebApp:Url</c>, renders its template, and sends it through the one <see cref="IEmailSender"/>.
/// </summary>
public sealed class EmailNotificationService(
    IEmailSender emailSender,
    IOptions<MailserverConfiguration> mailserverOptions,
    IOptions<WebAppSettings> webAppOptions
) : IEmailNotificationService
{
    private readonly IEmailSender _emailSender = emailSender;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;
    private readonly WebAppSettings _webApp = webAppOptions.Value;

    public Task SendInvitationAsync(InvitationEmailModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        // The token goes in the link's fragment, which browsers never send to a server.
        var link = _webApp.LinkWithFragment("/invite", [new("t", model.Token)]);
        return _emailSender.SendAsync(
            model.To,
            _mailserver.FromAddress,
            InvitationEmail.Subject(model.InviterName, model.ListName),
            InvitationEmail.Body(model.InviterName, model.ListName, link, model.ExpiresAtUtc),
            InvitationEmail.Html(model.InviterName, model.ListName, link, model.ExpiresAtUtc),
            cancellationToken
        );
    }
}
