using Cartly.Core.Aggregates.ListInvitationAggregate;

namespace Cartly.UseCases.Invitations.Revoke;

/// <summary>Makes an invitation unusable at once. Owner only; idempotent.</summary>
public record RevokeInvitationCommand(ShoppingListId ListId, ListInvitationId InvitationId)
    : ICommand<Result>;
