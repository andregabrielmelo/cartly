using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Invitations.Create;

/// <summary>
/// Invites someone to a list as an editor or a viewer: by email (single use, for that address,
/// and emailed to it) or as a link for up to <paramref name="MaxUses"/> people. Owner only.
/// </summary>
public record CreateInvitationCommand(
    ShoppingListId ListId,
    ShoppingListRole Role,
    EmailAddress? InviteeEmail,
    int? ExpiresInDays,
    int? MaxUses
) : ICommand<Result<CreatedInvitationDto>>;
