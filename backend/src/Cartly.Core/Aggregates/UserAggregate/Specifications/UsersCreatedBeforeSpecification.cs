namespace Cartly.Core.Aggregates.UserAggregate.Specifications;

/// <summary>Those of the given users created before <paramref name="cutoff"/>, tracked, to delete them.</summary>
public class UsersCreatedBeforeSpecification : Specification<User>
{
    public UsersCreatedBeforeSpecification(
        IReadOnlyCollection<UserId> ids,
        DateTimeOffset cutoff
    ) => Query.Where(user => ids.Contains(user.Id) && user.CreatedAtUtc < cutoff);
}
