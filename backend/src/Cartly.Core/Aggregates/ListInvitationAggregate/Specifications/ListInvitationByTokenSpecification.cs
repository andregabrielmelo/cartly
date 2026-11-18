namespace Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;

/// <summary>The invitation whose token hashes to <paramref name="token"/>'s hash, tracked for a use.</summary>
public class ListInvitationByTokenSpecification : SingleResultSpecification<ListInvitation>
{
    public ListInvitationByTokenSpecification(string token)
    {
        var hash = ListInvitation.HashToken(token);
        Query.Where(invitation => invitation.TokenHash == hash);
    }
}
