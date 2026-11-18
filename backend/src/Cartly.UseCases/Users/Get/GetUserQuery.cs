using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Caching;

namespace Cartly.UseCases.Users.Get;

public record GetUserQuery(UserId UserId) : IQuery<Result<UserDto>>, ICacheable
{
    public string CacheKey => $"{nameof(GetUserQuery)}-{UserId.Value}";

    public IReadOnlyCollection<string> CacheTags => [Caching.CacheTags.User(UserId)];
}
