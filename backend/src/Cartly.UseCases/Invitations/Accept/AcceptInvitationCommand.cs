namespace Cartly.UseCases.Invitations.Accept;

/// <summary>
/// Joins the caller to the invitation's list as a member. Idempotent: someone already on the
/// list stays as they are, and the invitation isn't used. An email invitation needs the caller's
/// confirmed email to be the invitee's. Any token that can't be used, including one for a list
/// other than <paramref name="ListId"/>, is the same <c>NotFound</c>.
/// </summary>
public record AcceptInvitationCommand(
    Core.Aggregates.ShoppingListAggregate.ShoppingListId ListId,
    string Token
) : ICommand<Result<AcceptedInvitationDto>>;

/// <summary>The caller's membership: the list, the caller and their role on it.</summary>
public sealed record AcceptedInvitationDto(
    Core.Aggregates.ShoppingListAggregate.ShoppingListId ListId,
    Core.Aggregates.UserAggregate.UserId UserId,
    Core.Aggregates.ShoppingListAggregate.ShoppingListRole Role
);
