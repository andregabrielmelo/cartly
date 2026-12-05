using Cartly.UseCases.Sorting;

namespace Cartly.UseCases.Users.ListUsers;

/// <summary>Reads pages of users straight into DTOs. Implemented in Infrastructure.</summary>
public interface IListUsersQueryService
{
    /// <summary>
    /// A page of the users whose name contains <paramref name="search"/> (ignoring case and
    /// accents; every user when it's empty), in <paramref name="sort"/>'s order, then by id.
    /// </summary>
    Task<PagedResult<UserDto>> ListAsync(
        int page,
        int perPage,
        SortOrder<UserSortField> sort,
        string search,
        CancellationToken cancellationToken
    );
}
