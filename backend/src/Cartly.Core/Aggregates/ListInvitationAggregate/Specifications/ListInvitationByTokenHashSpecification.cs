namespace Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;

/// <summary>The invitation whose token has the given hash, tracked for a use.</summary>
public class ListInvitationByTokenHashSpecification : SingleResultSpecification<ListInvitation>
{
    /// <param name="tokenHash">The SHA-256 hash of the invitation's token.</param>
    public ListInvitationByTokenHashSpecification(byte[] tokenHash) =>
        Query.Where(invitation => invitation.TokenHash == tokenHash);
}
