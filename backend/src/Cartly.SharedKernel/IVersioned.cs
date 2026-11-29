namespace Cartly.SharedKernel;

/// <summary>
/// An aggregate root with an application-managed concurrency version (ADR 024): an opaque token,
/// increased by every change to the aggregate (its root or anything inside it), so the root's row
/// changes with any of them and EF Core's check on it guards the whole aggregate. This interface
/// only reads the version; the aggregate owns the increment, in a private <c>MarkUpdated()</c>
/// called only when something actually changed.
/// </summary>
/// <remarks>
/// Implementing it doesn't configure EF Core: the entity's configuration must mark
/// <see cref="Version"/> with <c>IsConcurrencyToken()</c>, which the integration test
/// <c>VersionedEntitiesUseTheirVersionAsConcurrencyToken</c> checks.
/// </remarks>
public interface IVersioned
{
    /// <summary>The aggregate's version: 1 when it's created, then increased by each change.</summary>
    int Version { get; }
}
