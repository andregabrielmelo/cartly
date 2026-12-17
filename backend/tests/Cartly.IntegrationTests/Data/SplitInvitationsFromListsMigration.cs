using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// <c>SplitInvitationsFromLists</c> (ADR 045) is written by hand to keep the invitations already
/// made, and moves their list to a link and back. <see cref="MigrationDrift"/> only compares schemas.
/// </summary>
public class SplitInvitationsFromListsMigration(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private const string Before = "20261216002745_ShortenInviteeEmail";
    private const string After = "20261217012141_SplitInvitationsFromLists";

    private const string ConstraintNames =
        "SELECT string_agg(conname, ',' ORDER BY conname) FROM pg_constraint "
        + "WHERE conrelid = 'list_invitations'::regclass";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task KeepsEachInvitationWithItsListBothWays()
    {
        var connectionString = await PostgresTestDatabase.NewDatabaseConnectionStringAsync();
        DbContext.Database.SetConnectionString(connectionString);
        var migrator = DbContext.GetService<IMigrator>();
        await migrator.MigrateAsync(Before, CancellationToken);
        var (listId, invitationId) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await ExecuteAsync(
            $"""
            INSERT INTO users (id, name) OVERRIDING SYSTEM VALUE VALUES (1, 'Ada');
            INSERT INTO shopping_lists
                (id, owner_id, name, currency, created_at_utc, updated_at_utc, version)
            VALUES ('{listId}', 1, 'Groceries', 'BRL', now(), now(), 1);
            INSERT INTO list_invitations
                (id, shopping_list_id, invited_by, token_hash, created_at_utc, expires_at_utc, max_uses, uses, version)
            VALUES ('{invitationId}', '{listId}', 1, '\x01', now(), now(), 5, 2, 3);
            """
        );

        var constraintsBefore = await ScalarAsync(ConstraintNames);

        await migrator.MigrateAsync(After, CancellationToken);

        (
            await ScalarAsync(
                """
                SELECT link.shopping_list_id FROM shopping_list_invitations AS link
                JOIN invitations ON invitations.id = link.invitation_id
                WHERE invitations.uses = 2 AND invitations.version = 3
                """
            )
        ).ShouldBe(listId);

        await migrator.MigrateAsync(Before, CancellationToken);

        (
            await ScalarAsync("SELECT shopping_list_id FROM list_invitations WHERE uses = 2")
        ).ShouldBe(listId);

        (await ScalarAsync(ConstraintNames)).ShouldBe(constraintsBefore);

        async Task ExecuteAsync(string sql)
        {
            await using var source = NpgsqlDataSource.Create(connectionString);
            await using var command = source.CreateCommand(sql);
            await command.ExecuteNonQueryAsync(CancellationToken);
        }

        async Task<object?> ScalarAsync(string sql)
        {
            await using var source = NpgsqlDataSource.Create(connectionString);
            await using var command = source.CreateCommand(sql);
            return await command.ExecuteScalarAsync(CancellationToken);
        }
    }
}
