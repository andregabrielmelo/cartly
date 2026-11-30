namespace Cartly.SharedKernel;

/// <summary>
/// An aggregate under optimistic locking (ADR 024): an application-managed version, increased by
/// every real change to the aggregate (its root or anything inside it), so the root's row changes
/// with any of them and EF Core's check on the version guards the whole aggregate. A save that
/// loses a race is a <see cref="ConcurrencyConflictException"/> (409); nothing retries it.
/// </summary>
/// <remarks>
/// Implementing it doesn't configure EF Core: the entity's configuration must mark
/// <see cref="Version"/> with <c>IsConcurrencyToken()</c>, which the integration test
/// <c>OptimisticLocksUseTheirVersionAsConcurrencyToken</c> checks.
/// </remarks>
public interface IOptimisticLock
{
    /// <summary>The aggregate's version: 1 when it's created, then increased by each change.</summary>
    int Version { get; }

    /// <summary>
    /// Increases <see cref="Version"/>. The aggregate's own methods call it after each real change,
    /// never for an idempotent repeat or a refused change.
    /// </summary>
    void IncreaseVersion();
}
