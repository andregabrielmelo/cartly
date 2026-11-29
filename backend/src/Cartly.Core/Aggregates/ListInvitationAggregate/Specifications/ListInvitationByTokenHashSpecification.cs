namespace Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;

/// <summary>The invitation whose token has <paramref name="tokenHash"/>, tracked for a use.</summary>
public class ListInvitationByTokenHashSpecification : SingleResultSpecification<ListInvitation>
{
    public ListInvitationByTokenHashSpecification(byte[] tokenHash) =>
        Query.Where(invitation => invitation.TokenHash == tokenHash);
}
