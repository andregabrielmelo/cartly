namespace Cartly.Core.Interfaces;

/// <summary>
/// An aggregate under optimistic locking (ADR 024): an application-managed version that
/// Infrastructure's <c>OptimisticLockInterceptor</c> raises on every save that changes the
/// aggregate, its root or anything inside it (an item added to a list raises the list's version).
/// An entity opts in by implementing it and declaring <see cref="Version"/> with a private setter,
/// which EF writes through: <c>public int Version { get; private set; } = 1;</c>. The domain never
/// changes it itself. A save that loses a race throws EF Core's
/// <c>DbUpdateConcurrencyException</c> (409); nothing retries it.
/// </summary>
/// <remarks>
/// Implementing it doesn't configure EF Core: the entity's configuration must mark
/// <see cref="Version"/> with <c>IsConcurrencyToken()</c>, which the integration test
/// <c>OptimisticLockEntitiesUseTheirVersionAsConcurrencyToken</c> checks. Cartly's own:
/// Redakas.EntityFrameworkCore defines the shared one, and Core can't reference an EF Core package
/// (ADR 041).
/// </remarks>
public interface IHasOptimisticLock
{
    /// <summary>The aggregate's version: 1 when it's created, then raised by each save that changes it.</summary>
    int Version { get; }
}
