using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.Invitations.ListInvitations;

/// <summary>A list's open invitations, without their tokens. Owner only.</summary>
public record ListInvitationsQuery(ShoppingListId ListId)
    : IQuery<Result<IReadOnlyList<InvitationDto>>>;
