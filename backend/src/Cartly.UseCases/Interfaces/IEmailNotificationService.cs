namespace Cartly.UseCases.Interfaces;

/// <summary>
/// The emails a use case asks for (an output port). Use cases say what to tell whom; how the
/// email looks, how its links are built and how it's sent belong to Infrastructure
/// (<c>EmailNotificationService</c>). Account emails aren't here: ASP.NET Core Identity sends them
/// through its own <c>IEmailSender&lt;TUser&gt;</c>.
/// </summary>
public interface IEmailNotificationService
{
    /// <summary>Emails an invitation to a shopping list, with a link that opens it.</summary>
    Task SendInvitationAsync(InvitationEmailModel model, CancellationToken cancellationToken);
}
