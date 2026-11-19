using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Cartly.Infrastructure.Data.Interceptors;

/// <summary>
/// Sets <see cref="IHasTimestamps"/> before each save: both timestamps on an added entity, and a
/// later <c>UpdatedAtUtc</c> on a changed one. A change to an entity inside an aggregate (a list's
/// item or member) also moves its root's <c>UpdatedAtUtc</c>, so the root's row is updated in the
/// same save and its row version (<c>xmin</c>) covers the whole aggregate: two writes that race on
/// any part of it conflict (ADR 020). <c>UpdatedAtUtc</c> always moves forward, by at least a
/// microsecond (the smallest step Postgres keeps), so the row changes even when the clock hasn't.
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
                var updated = entry.Property(nameof(IHasTimestamps.UpdatedAtUtc));
                var current = (DateTimeOffset)updated.CurrentValue!;
                updated.CurrentValue = now > current ? now : current.AddMicroseconds(1);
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
                && KeyMatches(entry, foreignKey.PrincipalKey, keyValues)
            );
            if (root is not null)
            {
                yield return root;
            }
        }
    }

    private static bool KeyMatches(EntityEntry entry, IKey key, object?[] values) =>
        key
            .Properties.Select(property => entry.Property(property.Name).CurrentValue)
            .SequenceEqual(values);
}
