namespace Cartly.Core.Aggregates.InvitationAggregate.Specifications;

/// <summary>The invitation whose token has the given hash, tracked for a use.</summary>
public class InvitationByTokenHashSpecification : SingleResultSpecification<Invitation>
{
    /// <param name="tokenHash">The SHA-256 hash of the invitation's token.</param>
    public InvitationByTokenHashSpecification(byte[] tokenHash) =>
        Query.Where(invitation => invitation.TokenHash == tokenHash);
}
