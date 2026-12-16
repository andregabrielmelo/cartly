using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.Invitations.Create;

/// <summary>
/// Invites someone to a list: by email (single use, for that address,
/// and emailed to it) or as a link for up to <paramref name="MaxUses"/> people. Owner only.
/// </summary>
public record CreateInvitationCommand(
    ShoppingListId ListId,
    string? InviteeEmail,
    int? ExpiresInDays,
    int? MaxUses
) : ICommand<Result<CreatedInvitationDto>>;
