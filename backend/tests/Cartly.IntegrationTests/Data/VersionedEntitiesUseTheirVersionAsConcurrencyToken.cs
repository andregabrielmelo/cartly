namespace Cartly.IntegrationTests.Data;

/// <summary>
/// <see cref="IVersioned"/> only reads a version; EF Core checks it only when the entity's
/// configuration marks it as a concurrency token (ADR 024). This catches a versioned aggregate
/// whose configuration forgot it, which would silently lose races.
/// </summary>
public class VersionedEntitiesUseTheirVersionAsConcurrencyToken(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    [Fact]
    public void MarksEveryVersionedEntitysVersionAsAConcurrencyToken()
    {
        var versioned = DbContext
            .Model.GetEntityTypes()
            .Where(entityType => typeof(IVersioned).IsAssignableFrom(entityType.ClrType))
            .ToList();

        versioned.ShouldNotBeEmpty();
        versioned.ShouldAllBe(entityType =>
            entityType.FindProperty(nameof(IVersioned.Version))!.IsConcurrencyToken
        );
    }
}
