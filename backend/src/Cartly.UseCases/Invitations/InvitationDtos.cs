using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.Invitations;

/// <summary>An open invitation, as its list's owner sees it. Never carries the token.</summary>
public sealed record InvitationDto(
    ListInvitationId Id,
    ShoppingListRole Role,
    string? InviteeEmail,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    int MaxUses,
    int Uses
)
{
    public static InvitationDto From(ListInvitation invitation) =>
        new(
            invitation.Id,
            invitation.Role,
            invitation.InviteeEmail,
            invitation.CreatedAtUtc,
            invitation.ExpiresAtUtc,
            invitation.MaxUses,
            invitation.Uses
        );
}

/// <summary>A new invitation with its token: the only time the token is ever returned.</summary>
/// <param name="EmailSent">For an email invitation, whether the email went out; share the link otherwise.</param>
public sealed record CreatedInvitationDto(InvitationDto Invitation, string Token, bool EmailSent);

/// <summary>What someone holding a token may see before accepting: no more than this.</summary>
public sealed record InvitationPreviewDto(
    ShoppingListName ListName,
    UserName? InvitedBy,
    ShoppingListRole Role,
    bool ForEmail
);
