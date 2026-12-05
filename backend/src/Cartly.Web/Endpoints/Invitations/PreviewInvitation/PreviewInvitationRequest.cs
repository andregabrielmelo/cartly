namespace Cartly.Web.Endpoints.Invitations.PreviewInvitation;

/// <summary>An invitation's token, in the body: never in a URL, and never on a GET.</summary>
public sealed class PreviewInvitationRequest
{
    public required string Token { get; set; }
}
