namespace Cartly.Web.Endpoints.Invitations.Revoke;

public sealed class RevokeInvitationRequest
{
    public Guid Id { get; set; }

    public Guid InvitationId { get; set; }
}
