using Cartly.Core.Interfaces;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// <see cref="IHasOptimisticLock"/> only reads a version; EF Core checks it only when the entity's
/// configuration marks it as a concurrency token (ADR 024). This catches an aggregate under optimistic locking
/// whose configuration forgot it, which would silently lose races.
/// </summary>
public class OptimisticLockEntitiesUseTheirVersionAsConcurrencyToken(
    PostgresDatabaseFixture database
) : BaseEfRepoTestFixture(database)
{
    [Fact]
    public void MarksEveryOptimisticLocksVersionAsAConcurrencyToken()
    {
        var versioned = DbContext
            .Model.GetEntityTypes()
            .Where(entityType => typeof(IHasOptimisticLock).IsAssignableFrom(entityType.ClrType))
            .ToList();

        versioned.ShouldNotBeEmpty();
        versioned.ShouldAllBe(entityType =>
            entityType.FindProperty(nameof(IHasOptimisticLock.Version))!.IsConcurrencyToken
        );
    }
}
