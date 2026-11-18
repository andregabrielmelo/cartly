namespace Cartly.Core.Interfaces;

/// <summary>
/// Emails a list invitation's link to the invitee. Implemented in Infrastructure
/// (<c>InvitationEmailSender</c>), which builds the link from the web app's address, with the
/// token in the URL fragment so it never reaches a server log; used by <c>CreateInvitationHandler</c>.
/// </summary>
public interface IInvitationEmailSender
{
    Task SendAsync(
        string to,
        string inviterName,
        string listName,
        string role,
        string token,
        DateTimeOffset expiresAtUtc,
        CancellationToken cancellationToken
    );
}
