using Cartly.UseCases.Caching;
using Cartly.UseCases.Constants;

namespace Cartly.UseCases.Users.ListUsers;

/// <summary>
/// A page of users. Cacheable: the page is the same for everyone the endpoint lets in
/// (<c>users:read</c>), keyed by the page and its size. Any user write drops every cached page
/// (<see cref="CacheTags.UserList"/>).
/// </summary>
public record ListUsersQuery(int? Page = 1, int? PerPage = PaginationConstants.DefaultPageSize)
    : IQuery<Result<PagedResult<UserDto>>>,
        ICacheable
{
    /// <summary>The page asked for, or the first.</summary>
    public int EffectivePage => Page ?? 1;

    /// <summary>The page size asked for, or the default.</summary>
    public int EffectivePerPage => PerPage ?? PaginationConstants.DefaultPageSize;

    public string CacheKey => $"{nameof(ListUsersQuery)}-{EffectivePage}-{EffectivePerPage}";

    public IReadOnlyCollection<string> CacheTags => [Caching.CacheTags.UserList];
}
