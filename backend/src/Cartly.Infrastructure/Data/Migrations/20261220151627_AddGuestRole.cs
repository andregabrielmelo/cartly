using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartly.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261220151627_AddGuestRole : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            table: "asp_net_roles",
            columns: new[] { "id", "concurrency_stamp", "name", "normalized_name" },
            values: new object[] { 3, "5e0c7a93-1b4f-4d2e-a6c8-9f3b2d1e0c03", "Guest", "GUEST" }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(table: "asp_net_roles", keyColumn: "id", keyValue: 3);
    }
}
