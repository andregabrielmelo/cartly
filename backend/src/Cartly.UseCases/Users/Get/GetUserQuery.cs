using Cartly.UseCases.Caching;

namespace Cartly.UseCases.Users.Get;

// Spike: inside the namespace, so it wins over the global Ardalis.Result using.
using Cartly.SharedKernel.Results;

public record GetUserQuery(UserId UserId) : IQuery<Result<UserDto>>, ICacheable
{
    public string CacheKey => $"{nameof(GetUserQuery)}-{UserId.Value}";

    public IReadOnlyCollection<string> CacheTags => [Caching.CacheTags.User(UserId)];
}
