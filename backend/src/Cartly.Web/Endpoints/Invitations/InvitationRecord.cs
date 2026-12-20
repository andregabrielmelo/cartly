using Cartly.UseCases.Invitations;

namespace Cartly.Web.Endpoints.Invitations;

/// <summary>An open invitation. The token is never listed: it exists only in the link.</summary>
public sealed record InvitationRecord(
    Guid Id,
    string? InviteeEmail,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    int MaxUses,
    int Uses
)
{
    public static InvitationRecord From(InvitationDto invitation) =>
        new(
            invitation.Id.Value,
            invitation.InviteeEmail?.Address,
            invitation.CreatedAtUtc,
            invitation.ExpiresAtUtc,
            invitation.MaxUses,
            invitation.Uses
        );
}
