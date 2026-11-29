namespace Cartly.Core.Aggregates.UserAggregate.Specifications;

/// <summary>The profiles of several users, for showing their names. Read-only.</summary>
public class UsersByIdsSpecification : Specification<User>
{
    public UsersByIdsSpecification(IReadOnlyCollection<UserId> ids) =>
        Query.Where(user => ids.Contains(user.Id)).AsNoTracking();
}
