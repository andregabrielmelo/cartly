using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cartly.Infrastructure.Data.Interceptors;

/// <summary>
/// Sets <see cref="IHasTimestamps"/> before each save, to the save's time: both timestamps on an
/// added entity, and <c>UpdatedAtUtc</c> on a changed one. A change to an entity inside an
/// aggregate (a list's item or member) also sets its root's <c>UpdatedAtUtc</c>, so it says when the
/// aggregate last changed. Concurrency isn't this interceptor's job: the aggregate increases its
/// own <see cref="IOptimisticLock.Version"/> (ADR 024), which writes the root's row even when the clock
/// hasn't moved.
/// </summary>
internal sealed class TimestampInterceptor(TimeProvider time) : SaveChangesInterceptor
{
    private readonly TimeProvider _time = time;

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result
    )
    {
        SetTimestamps(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        SetTimestamps(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void SetTimestamps(DbContext? context)
    {
        if (context is null)
        {
            return;
        }
        var now = _time.GetUtcNow();
        var entries = context.ChangeTracker.Entries().ToList();

        // Roots whose aggregate changed only through an entity inside it.
        var touchedRoots = entries
            .Where(entry =>
                entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && entry.Entity is not IAggregateRoot
            )
            .SelectMany(child => RootsOf(child, entries))
            .ToHashSet();

        foreach (var entry in entries.Where(entry => entry.Entity is IHasTimestamps))
        {
            if (entry.State == EntityState.Added)
            {
                entry.Property(nameof(IHasTimestamps.CreatedAtUtc)).CurrentValue = now;
                entry.Property(nameof(IHasTimestamps.UpdatedAtUtc)).CurrentValue = now;
            }
            else if (entry.State == EntityState.Modified || touchedRoots.Contains(entry))
            {
                entry.Property(nameof(IHasTimestamps.UpdatedAtUtc)).CurrentValue = now;
            }
        }
    }

    /// <summary>
    /// The tracked roots <paramref name="child"/> belongs to: principals with timestamps that
    /// navigate to it, as <c>ShoppingList.Items</c> does. A foreign key the principal doesn't
    /// navigate along (a member's user) is a reference to another aggregate, not ownership.
    /// </summary>
    private static IEnumerable<EntityEntry> RootsOf(
        EntityEntry child,
        IReadOnlyList<EntityEntry> entries
    )
    {
        foreach (var foreignKey in child.Metadata.GetForeignKeys())
        {
            if (
                foreignKey.PrincipalToDependent is null
                || !typeof(IHasTimestamps).IsAssignableFrom(foreignKey.PrincipalEntityType.ClrType)
            )
            {
                continue;
            }
            var keyValues = foreignKey
                .Properties.Select(property => child.Property(property.Name).CurrentValue)
                .ToArray();
            var root = entries.FirstOrDefault(entry =>
                entry.Metadata == foreignKey.PrincipalEntityType
                && foreignKey
                    .PrincipalKey.Properties.Select(property =>
                        entry.Property(property.Name).CurrentValue
                    )
                    .SequenceEqual(keyValues)
            );
            if (root is not null)
            {
                yield return root;
            }
        }
    }
}
