using Cartly.UseCases.Caching;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Sorting;

namespace Cartly.UseCases.Users.ListUsers;

/// <summary>
/// A page of users, sorted (by id when no order is given) and optionally searched by name.
/// Cacheable: the page is the same for everyone the endpoint lets in (<c>users:read</c>), keyed
/// by everything the result depends on. Any user write drops every cached page
/// (<see cref="CacheTags.UserList"/>).
/// </summary>
public record ListUsersQuery(
    int? Page = 1,
    int? PerPage = PaginationConstants.DefaultPageSize,
    SortOrder<UserSortField>? Sort = null,
    string? Search = null
) : IQuery<Result<PagedResult<UserDto>>>, ICacheable
{
    /// <summary>The page asked for, or the first.</summary>
    public int EffectivePage => Page ?? 1;

    /// <summary>The page size asked for, or the default.</summary>
    public int EffectivePerPage => PerPage ?? PaginationConstants.DefaultPageSize;

    /// <summary>The order asked for, or by id.</summary>
    public SortOrder<UserSortField> EffectiveSort => Sort ?? new(UserSortField.Id);

    /// <summary>The search text, trimmed, or empty for none.</summary>
    public string EffectiveSearch => Search?.Trim() ?? string.Empty;

    public string CacheKey =>
        $"{nameof(ListUsersQuery)}-{EffectivePage}-{EffectivePerPage}-{EffectiveSort}-{EffectiveSearch}";

    public IReadOnlyCollection<string> CacheTags => [Caching.CacheTags.UserList];
}
