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
            item => item.Price,
            price =>
            {
                price.ComplexProperty(
                    p => p.Amount,
                    money =>
                    {
                        money
                            .Property(m => m.Amount)
                            .HasColumnName("price_amount")
                            .HasPrecision(12, 2);
                        money.Property(m => m.Currency).HasColumnName("price_currency");
                    }
                );
                price.Property(p => p.Basis).HasColumnName("price_basis");
            }
        );
        builder.Property(item => item.LineTotal).HasPrecision(12, 2);

        // Who added or checked an item is kept as a plain id: the item stays when that user leaves.
        builder.Property(item => item.AddedBy).HasVogenConversion().IsRequired();
        builder
            .Property(item => item.CheckedBy)
            .HasConversion<VogenEfCoreConverters.UserIdEfCoreValueConverter>();

        builder.HasIndex(item => new { item.ShoppingListId, item.Position });
    }
}
