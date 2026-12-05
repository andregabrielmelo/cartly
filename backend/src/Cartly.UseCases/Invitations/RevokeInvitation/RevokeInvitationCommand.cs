using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.Invitations.RevokeInvitation;

/// <summary>Makes an invitation unusable at once. Owner only; idempotent.</summary>
public record RevokeInvitationCommand(ShoppingListId ListId, ListInvitationId InvitationId)
    : ICommand<Result>;
