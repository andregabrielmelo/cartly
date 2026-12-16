using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Sorting;
using Cartly.UseCases.Users.List;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>Query steps over users that any query service can reuse.</summary>
internal static class UserQueryExtensions
{
    /// <summary>
    /// The users in <paramref name="sort"/>'s order, ending with the id so pages never overlap or
    /// skip a user. EF Core leaves the second id out when they're already sorted by it.
    /// </summary>
    public static IOrderedQueryable<User> ApplyOrdering(
        this IQueryable<User> users,
        SortOrder<UserSortField> sort
    )
    {
        var ordered = sort.Field switch
        {
            UserSortField.Id => sort.Descending
                ? users.OrderByDescending(user => user.Id)
                : users.OrderBy(user => user.Id),
            UserSortField.Name => sort.Descending
                ? users.OrderByDescending(user => user.Name)
                : users.OrderBy(user => user.Name),
            // Only a bug reaches this: the endpoint accepts only the enum's names.
            _ => throw new ArgumentOutOfRangeException(
                nameof(sort),
                sort.Field,
                "Unknown sort field."
            ),
        };
        return ordered.ThenBy(user => user.Id);
    }
}
