namespace Cartly.UseCases.Invitations.Accept;

/// <summary>
/// Joins the caller to the invitation's list with its role. Idempotent: someone already on the
/// list keeps their role, and the invitation isn't used. An email invitation needs the caller's
/// confirmed email to be the invitee's. Any token that can't be used is the same <c>NotFound</c>.
/// </summary>
public record AcceptInvitationCommand(string Token) : ICommand<Result<AcceptedInvitationDto>>;

public sealed record AcceptedInvitationDto(
    Core.Aggregates.ShoppingListAggregate.ShoppingListId ListId
);
