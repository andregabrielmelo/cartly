using Cartly.UseCases.Invitations;

namespace Cartly.Web.Endpoints.Invitations;

/// <summary>An open invitation. The token is never listed: it exists only in the link.</summary>
public sealed record InvitationRecord(
    Guid Id,
    string Role,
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
            invitation.Role.ToString(),
            invitation.InviteeEmail,
            invitation.CreatedAtUtc,
            invitation.ExpiresAtUtc,
            invitation.MaxUses,
            invitation.Uses
        );
}

/// <summary>
/// A new invitation with its token, returned this once. The app's link is
/// <c>/invite#t={token}</c>; the token goes in the fragment so it never reaches a server log.
/// </summary>
public sealed record CreatedInvitationResponse(
    InvitationRecord Invitation,
    string Token,
    bool EmailSent
);

public sealed record InvitationPreviewResponse(
    string ListName,
    string? InvitedBy,
    string Role,
    bool ForEmail
);

public sealed record AcceptInvitationResponse(Guid ListId);

/// <summary>An invitation's token, always in a POST body: never in a URL, and never on a GET.</summary>
public sealed class InvitationTokenRequest
{
    public required string Token { get; set; }
}

public sealed class InvitationTokenValidator : Validator<InvitationTokenRequest>
{
    public InvitationTokenValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(100);
    }
}
