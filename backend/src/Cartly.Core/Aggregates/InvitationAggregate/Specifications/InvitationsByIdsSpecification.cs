namespace Cartly.Core.Aggregates.InvitationAggregate.Specifications;

/// <summary>Several invitations, open or not, tracked to delete them.</summary>
public class InvitationsByIdsSpecification : Specification<Invitation>
{
    public InvitationsByIdsSpecification(IReadOnlyCollection<InvitationId> ids) =>
        Query.Where(invitation => ids.Contains(invitation.Id));
}
