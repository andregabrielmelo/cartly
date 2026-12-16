---
title: "HybridCache and Redis"
weight: 40
---

# HybridCache and Redis

## Overview
[HybridCache](https://learn.microsoft.com/en-us/aspnet/core/performance/caching/hybrid) is .NET's two-level cache:
- **L1** is in each process's memory: fast, but per instance.
- **L2** is a distributed cache shared by every instance. Here that's [Redis](https://redis.io/), through StackExchange.Redis.

`GetOrCreateAsync` reads L1, then L2, and runs your factory only on a miss. Concurrent misses for the same key share one factory call (stampede protection). Entries can carry **tags**, and `RemoveByTagAsync` invalidates every entry with a tag at once.

## Why Cartly uses it
Some reads, a user's profile and the users list, are asked for far more often than they change. HybridCache gives them a cache with one API, stampede protection and tag invalidation, without a port of Cartly's own. Redis as L2 keeps several API instances consistent.

The decision, including how outages are handled, is [ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}}).

## Configuration
- **Registration:** `backend/src/Cartly.Infrastructure/InfrastructureServiceExtensions.cs`, with `AddRedisDistributedCache("cache", ...)` and `AddHybridCache()`. Redis's health check is off, so an outage never fails `/health`, and the client fails fast while disconnected (`BacklogPolicy.FailFast`) instead of queueing commands.
- **Lifetimes:** the `Caching` settings (`Infrastructure/Caching/CachingSettings.cs`), one pair per cache profile, all validated at startup:

  | Profile | `Expiration` (L2) | `LocalExpiration` (L1) |
  |---|---|---|
  | `None` (the default) | 10 minutes | 1 minute |
  | `Short` | 1 minute | 15 seconds |
  | `Long` | 1 hour | 5 minutes |

- **The `cache` connection string** comes from the AppHost in development. Functional tests share one Redis container (`tests/Shared/RedisTestCache.cs`), and each test host uses its own key prefix.

## Usage in Cartly
**A query opts in** by implementing `ICacheable`, which declares a key, tags and, optionally, a profile. Its handler contains no cache code.

`backend/src/Cartly.UseCases/Users/GetCurrent/GetCurrentUserQuery.cs`:
```csharp
public record GetCurrentUserQuery(UserId UserId) : IQuery<Result<CurrentUserDto>>, ICacheable
{
    public string CacheKey => $"{nameof(GetCurrentUserQuery)}-v2-{UserId.Value}";

    public IReadOnlyCollection<string> CacheTags => [Caching.CacheTags.User(UserId)];
}
```

**`CachingBehavior` does the caching** (`Web/Behaviors/CachingBehavior.cs`). It's a [Mediator]({{< relref "stack/mediator" >}}) pipeline behavior that wraps every query, and it passes through any message that isn't `ICacheable`. It stores only successful results: a failure such as `NotFound` is returned to the caller but never cached, so a later request reaches the handler again.

`backend/src/Cartly.Web/Behaviors/CachingBehavior.cs`:
```csharp
if (message is not ICacheable cacheable)
{
    return await next(message, cancellationToken);
}
```

**Writes invalidate by tag,** after saving. Tags are used rather than keys because one write can change many cached results: updating a user changes their own reads and every page of the users list, whose keys include the page number and size.

`backend/src/Cartly.UseCases/Users/Update/UpdateUserHandler.cs`:
```csharp
await cache.RemoveByTagAsync(
    [CacheTags.User(user.Id), CacheTags.UserList],
    cancellationToken
);
```

Today three queries are cached:

| Query | Key | Tags | Invalidated by |
|---|---|---|---|
| `GetUserQuery` | `GetUserQuery-{id}` | `users:{id}` | updating or deleting that user |
| `GetCurrentUserQuery` | `GetCurrentUserQuery-v2-{id}` | `users:{id}` | updating or deleting that user |
| `ListUsersQuery` | `ListUsersQuery-{page}-{perPage}-{sort}-{search}` | `users:list` | any registration, update or delete |

## Caching and authorization
> [!WARNING]
> **A cache hit skips the handler, and with it any authorization the handler does.** On a hit, `CachingBehavior` returns the stored result without calling the handler. A `Forbidden` or `NotFound` that the handler would have decided for this caller never happens. Whether a query is safe to cache is a security decision, not only a performance one.

**Where authorization happens.** Cartly checks access in two places:
1. **The endpoint,** with `Permissions(...)` or `AllowAnonymous()` in `Configure()`. FastEndpoints checks this before the endpoint runs, so before Mediator and before `CachingBehavior`. It runs on every request, hit or miss: `GET /users/{id}` and `GET /users` require `users:read` whether or not the result is cached.
2. **The handler,** for rules that depend on the resource and the caller: "only people on this list", "your own profile, or anyone's with `users:write`". These are the checks a cache hit would skip.

**What's safe to cache.** A query may implement `ICacheable` only when:
- its handler does no per-caller authorization, because the endpoint's permission check covers everyone allowed to call it; and
- its result depends on nothing but its key.

`GetUserQuery` and `ListUsersQuery` qualify: anyone with `users:read` may see any profile, and the endpoint checks that permission. `GetCurrentUserQuery` qualifies because its key is the caller's own id. Its result holds no permissions, which the endpoint reads from the session instead.

**What isn't cached.** Shopping list queries are never cached. Their handlers decide per caller whether the list exists for them (`list.RoleOf`), so a cached list could be shown to someone it was never shared with.

**Keys when a cached shape changes.** A release that changes how a cached result is serialized needs a new key (`GetCurrentUserQuery-v2-{id}`): entries the old release wrote fail to deserialize, or come back with missing values, until they expire.

**Keys for per-caller data.** When a result depends on who asks, the caller's id is part of the key (`GetCurrentUserQuery-v2-{id}`), or the query isn't cached. Never cache a caller-dependent result under a key without the caller.

**When permissions or memberships change:**
- **Roles and permissions** live in the session's claims, not in any cached result. A change reaches the user at the next security-stamp check, within 30 minutes ([Identity and authentication]({{< relref "stack/identity-and-authentication" >}})), and the cache plays no part.
- **Profiles:** updating or deleting a user removes `users:{id}` and `users:list`, so the next read sees the change (but see the L1 gotcha below).
- **List memberships** don't touch the cache, since lists aren't cached.

**Outages fail safe.** Reads fail open: with Redis down, HybridCache logs, skips L2, and falls back to L1 and the handler. Writes fail closed: `RemoveByTagAsync` throws, so a write that saved its change answers 500 rather than leave a stale entry behind silently (ADR 017).

## Project conventions
- **Cache with `ICacheable`,** never by calling HybridCache from a query handler. Writes call `HybridCache.RemoveByTagAsync` directly, after saving.
- **A key is `nameof` the query plus everything its result depends on,** with defaults filled in (`ListUsersQuery` uses the effective page and size).
- **Every write that changes a cached result removes one of its tags.** That includes test helpers that create users outside a use case, such as `factory.CreateUserAsync`.
- **Results must round-trip through System.Text.Json,** because whole `Result<T>`s are stored. `CachedResultRoundTrip` checks the cached types. The `[JsonUnion]` structural classifier tells a value from an `Error` by property names, so a cached value must have no root property named `Description` or `Type`; `CachedResultShapes` checks every `ICacheable` query.
- **A new profile** is a `CacheProfile` value plus its defaults in `CachingSettings.Profiles`.

## Gotchas and limitations
- **Writes answer 500 when Redis is down,** even though the change was saved. This is the deliberate price of never serving stale data; the client can repeat the write safely.
- **L1 can lag behind on other instances.** A removal clears this instance's memory and Redis, but another instance may keep serving its in-memory copy until its `LocalExpiration`, at most a minute with the default profile. Keep `LocalExpiration` short.
- **Tests and the frozen clock.** HybridCache reads `TimeProvider`, which the functional tests freeze (`factory.Time`). An entry stored at the same instant its tag was removed counts as removed, so a test that expects a hit right after a removal advances the clock first.
- **`CachingBehavior` uses an exception internally** to keep failures out of the cache (`NotCachedException`). HybridCache stores nothing when the factory throws. A TODO in the file asks whether there's a better way.

## Further reading
- [HybridCache library in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/performance/caching/hybrid), Microsoft Learn.
- [Aspire Redis distributed caching integration](https://learn.microsoft.com/en-us/dotnet/aspire/caching/stackexchange-redis-distributed-caching-integration).
- [Cache a read]({{< relref "guides/cookbook#cache-a-read" >}}) in the Cookbook.
