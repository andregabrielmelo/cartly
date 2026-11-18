using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Identity;
using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// Emails list invitations. The link opens the web app's invite page with the token in the URL
/// fragment (<c>#t=…</c>), which browsers never send to a server, so it stays out of server and
/// proxy logs and <c>Referer</c> headers.
/// </summary>
public sealed class InvitationEmailSender(
    IEmailSender emailSender,
    IOptions<MailserverConfiguration> mailserverOptions,
    IOptions<AccountLinkSettings> linkOptions
) : IInvitationEmailSender
{
    private readonly IEmailSender _emailSender = emailSender;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;
    private readonly AccountLinkSettings _links = linkOptions.Value;

    public Task SendAsync(
        string to,
        string inviterName,
        string listName,
        string role,
        string token,
        DateTimeOffset expiresAtUtc,
        CancellationToken cancellationToken
    )
    {
        var link =
            $"{_links.ClientUrl.TrimEnd('/')}{_links.InvitePath}#t={Uri.EscapeDataString(token)}";
        var can = role == "Editor" ? "add and check items" : "see it";
        return _emailSender.SendAsync(
            to,
            _mailserver.FromAddress,
            $"{inviterName} shared the list \"{listName}\" with you",
            $"{inviterName} invited you to the shopping list \"{listName}\" on Cartly, where you "
                + $"can {can}.\n\nOpen the invitation:\n\n{link}\n\n"
                + $"It works once, for this email address, until {expiresAtUtc:yyyy-MM-dd HH:mm} UTC. "
                + "If you don't know who sent it, you can ignore this email.",
            cancellationToken
        );
    }
}
