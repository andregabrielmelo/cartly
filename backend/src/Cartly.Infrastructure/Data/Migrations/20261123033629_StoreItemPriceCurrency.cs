using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartly.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StoreItemPriceCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "price_currency",
                table: "shopping_list_items",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            // An item's price was stored without its currency, which was always the list's.
            migrationBuilder.Sql(
                """
                UPDATE shopping_list_items AS item
                SET price_currency = list.currency
                FROM shopping_lists AS list
                WHERE item.shopping_list_id = list.id AND item.price_amount IS NOT NULL;
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "price_currency", table: "shopping_list_items");
        }
    }
}
