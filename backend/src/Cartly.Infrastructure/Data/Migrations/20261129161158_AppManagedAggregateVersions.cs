using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartly.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Replaces Postgres' xmin with an application-managed version column (ADR 024). xmin is a
    /// system column, so nothing is renamed or dropped: each table gets a real <c>version</c>
    /// column, existing rows start at 1, and the default is dropped so the schema matches the
    /// model (MigrationDrift).
    /// </summary>
    public partial class AppManagedAggregateVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "shopping_lists", "list_invitations" })
            {
                migrationBuilder.AddColumn<int>(
                    name: "version",
                    table: table,
                    type: "integer",
                    nullable: false,
                    defaultValue: 1
                );
                migrationBuilder.Sql($"ALTER TABLE {table} ALTER COLUMN version DROP DEFAULT;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "version", table: "shopping_lists");
            migrationBuilder.DropColumn(name: "version", table: "list_invitations");
        }
    }
}
