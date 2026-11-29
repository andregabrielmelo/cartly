using Cartly.Core.Aggregates.ShoppingListAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class ShoppingListItemConfiguration : IEntityTypeConfiguration<ShoppingListItem>
{
    public void Configure(EntityTypeBuilder<ShoppingListItem> builder)
    {
        builder.ToTable("shopping_list_items");

        // Ids may come from the client (an idempotent add), so a new item always has one.
        builder.Property(item => item.Id).ValueGeneratedNever().HasVogenConversion();
        builder.Property(item => item.ShoppingListId).HasVogenConversion().IsRequired();

        builder
            .Property(item => item.Name)
            .HasVogenConversion()
            .HasMaxLength(ShoppingListItemName.MaxLength)
            .IsRequired();
        builder
            .Property(item => item.Note)
            .HasConversion<VogenEfCoreConverters.ShoppingListItemNoteEfCoreValueConverter>()
            .HasMaxLength(ShoppingListItemNote.MaxLength);

        // The value objects are stored whole, as optional complex types, in the item's row.
        builder.ComplexProperty(
            item => item.Quantity,
            quantity =>
            {
                quantity.Property(q => q.Value).HasColumnName("quantity_value").HasPrecision(12, 3);
                quantity.Property(q => q.Unit).HasColumnName("quantity_unit");
            }
        );
        builder.ComplexProperty(
            item => item.UnitPrice,
            unitPrice =>
            {
                unitPrice
                    .Property(money => money.Amount)
                    .HasColumnName("unit_price_amount")
                    .HasPrecision(12, 2);
                // Always the list's currency: stored per item for a simple mapping, and kept equal
                // by ShoppingList.EnsureCurrency, not by the database.
                unitPrice.Property(money => money.Currency).HasColumnName("unit_price_currency");
            }
        );
        // The line total's amount, for SQL summaries; the domain's LineTotal is a computed Money.
        builder
            .Property(item => item.LineTotalAmount)
            .HasColumnName("line_total")
            .HasPrecision(12, 2);
        builder.Ignore(item => item.LineTotal);

        // Who added or checked an item is kept as a plain id: the item stays when that user leaves.
        builder.Property(item => item.AddedBy).HasVogenConversion().IsRequired();
        builder
            .Property(item => item.CheckedBy)
            .HasConversion<VogenEfCoreConverters.UserIdEfCoreValueConverter>();

        builder.HasIndex(item => new { item.ShoppingListId, item.Position });
    }
}
