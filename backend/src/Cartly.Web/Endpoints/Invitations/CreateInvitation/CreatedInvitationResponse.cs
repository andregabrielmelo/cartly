namespace Cartly.Web.Endpoints.Invitations.CreateInvitation;

/// <summary>
/// A new invitation with its token, returned this once. The app's link is
/// <c>/invite#t={token}</c>; the token goes in the fragment so it never reaches a server log.
/// </summary>
public sealed record CreatedInvitationResponse(
    InvitationRecord Invitation,
    string Token,
    bool EmailSent
);
