using Cartly.UseCases.Caching;

namespace Cartly.UseCases.Users.GetCurrent;

/// <summary>
/// The caller's own profile. Cacheable: the endpoint passes the caller's id, so the key already
/// says whose profile it is, and the permissions come from the session, not from this result.
/// </summary>
public record GetCurrentUserQuery(UserId UserId) : IQuery<Result<CurrentUserDto>>, ICacheable
{
    // v3: GuestExpiresAtUtc (v2: the email is cached as a string). Entries from before don't
    // deserialize, so a release that changes a cached shape needs a new key.
    public string CacheKey => $"{nameof(GetCurrentUserQuery)}-v3-{UserId.Value}";

    public IReadOnlyCollection<string> CacheTags => [Caching.CacheTags.User(UserId)];
}
