namespace Cartly.Infrastructure.Caching;

/// <summary>One cache profile's lifetimes (<see cref="CachingSettings.Profiles"/>).</summary>
public sealed class CacheLifetime
{
    /// <summary>The whole lifetime of an entry, in Redis (L2).</summary>
    public TimeSpan Expiration { get; set; }

    /// <summary>The lifetime in each instance's memory (L1); at most <see cref="Expiration"/>.</summary>
    public TimeSpan LocalExpiration { get; set; }
}
