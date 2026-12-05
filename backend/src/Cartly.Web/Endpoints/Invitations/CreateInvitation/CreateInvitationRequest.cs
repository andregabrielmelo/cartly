namespace Cartly.Web.Endpoints.Invitations.CreateInvitation;

public sealed class CreateInvitationRequest
{
    public Guid Id { get; set; }

    /// <summary>Invite this address (single use, emailed to it); leave it out for a link.</summary>
    public string? Email { get; set; }

    /// <summary>1–30 days; 7 by default.</summary>
    public int? ExpiresInDays { get; set; }

    /// <summary>For a link: how many people may use it, 1–20 (default 1).</summary>
    public int? MaxUses { get; set; }
}
