using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartly.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class UseUnitPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A price for the whole line becomes a price per unit: the line total over the
            // quantity (a missing one counts as one), rounded to 2 decimals, the minor units of
            // every currency stored then (BRL, USD, EUR). line_total already holds the right total.
            migrationBuilder.Sql(
                """
                UPDATE shopping_list_items
                SET price_amount = round(price_amount / coalesce(quantity_value, 1), 2)
                WHERE price_basis = 'LineTotal' AND price_amount IS NOT NULL;
                """
            );

            migrationBuilder.DropColumn(name: "price_basis", table: "shopping_list_items");

            migrationBuilder.RenameColumn(
                name: "price_currency",
                table: "shopping_list_items",
                newName: "unit_price_currency"
            );

            migrationBuilder.RenameColumn(
                name: "price_amount",
                table: "shopping_list_items",
                newName: "unit_price_amount"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "unit_price_currency",
                table: "shopping_list_items",
                newName: "price_currency"
            );

            migrationBuilder.RenameColumn(
                name: "unit_price_amount",
                table: "shopping_list_items",
                newName: "price_amount"
            );

            migrationBuilder.AddColumn<string>(
                name: "price_basis",
                table: "shopping_list_items",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );
        }
    }
}
