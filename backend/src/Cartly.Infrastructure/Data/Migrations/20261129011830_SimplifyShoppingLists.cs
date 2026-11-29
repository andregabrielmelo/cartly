using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartly.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyShoppingLists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_checked",
                table: "shopping_list_items",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            // An item in the cart, or bought on a completed trip, stays checked.
            migrationBuilder.Sql(
                "UPDATE shopping_list_items SET is_checked = state IN ('InCart', 'Purchased');"
            );

            migrationBuilder.DropIndex(
                name: "ix_shopping_lists_owner_id_status",
                table: "shopping_lists"
            );

            migrationBuilder.DropColumn(name: "archived_from", table: "shopping_lists");

            migrationBuilder.DropColumn(name: "budget_amount", table: "shopping_lists");

            migrationBuilder.DropColumn(name: "completed_at_utc", table: "shopping_lists");

            migrationBuilder.DropColumn(name: "completed_by", table: "shopping_lists");

            migrationBuilder.DropColumn(name: "shopped_on", table: "shopping_lists");

            migrationBuilder.DropColumn(name: "status", table: "shopping_lists");

            migrationBuilder.DropColumn(name: "role", table: "shopping_list_members");

            migrationBuilder.DropColumn(name: "category", table: "shopping_list_items");

            migrationBuilder.DropColumn(name: "normalized_name", table: "shopping_list_items");

            migrationBuilder.DropColumn(name: "price_per_base_unit", table: "shopping_list_items");

            migrationBuilder.DropColumn(name: "state", table: "shopping_list_items");

            // The default only filled the existing rows; the model has none.
            migrationBuilder.Sql(
                "ALTER TABLE shopping_list_items ALTER COLUMN is_checked DROP DEFAULT;"
            );

            migrationBuilder.DropColumn(name: "role", table: "list_invitations");

            migrationBuilder.CreateIndex(
                name: "ix_shopping_lists_owner_id",
                table: "shopping_lists",
                column: "owner_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "ix_shopping_lists_owner_id", table: "shopping_lists");

            migrationBuilder.DropColumn(name: "is_checked", table: "shopping_list_items");

            migrationBuilder.AddColumn<string>(
                name: "archived_from",
                table: "shopping_lists",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "budget_amount",
                table: "shopping_lists",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at_utc",
                table: "shopping_lists",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "completed_by",
                table: "shopping_lists",
                type: "integer",
                nullable: true
            );

            migrationBuilder.AddColumn<DateOnly>(
                name: "shopped_on",
                table: "shopping_lists",
                type: "date",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "shopping_lists",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "shopping_list_members",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "shopping_list_items",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "normalized_name",
                table: "shopping_list_items",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<decimal>(
                name: "price_per_base_unit",
                table: "shopping_list_items",
                type: "numeric(14,4)",
                precision: 14,
                scale: 4,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "state",
                table: "shopping_list_items",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "list_invitations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.CreateIndex(
                name: "ix_shopping_lists_owner_id_status",
                table: "shopping_lists",
                columns: new[] { "owner_id", "status" }
            );
        }
    }
}
