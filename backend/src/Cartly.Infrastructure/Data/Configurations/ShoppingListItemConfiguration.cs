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
            .Property(item => item.NormalizedName)
            .HasMaxLength(ShoppingListItemName.MaxLength)
            .IsRequired();
        builder.Property(item => item.Category).IsRequired();
        builder
            .Property(item => item.Note)
            .HasConversion<VogenEfCoreConverters.ShoppingListItemNoteEfCoreValueConverter>()
            .HasMaxLength(ShoppingListItemNote.MaxLength);

        builder.Property(item => item.QuantityValue).HasPrecision(12, 3);
        builder.Property(item => item.PriceAmount).HasPrecision(12, 2);
        builder.Property(item => item.LineTotal).HasPrecision(12, 2);
        builder.Property(item => item.PricePerBaseUnit).HasPrecision(14, 4);
        builder.Property(item => item.State).IsRequired();

        // Who added or checked an item is kept as a plain id: the item stays when that user leaves.
        builder.Property(item => item.AddedBy).HasVogenConversion().IsRequired();
        builder
            .Property(item => item.CheckedBy)
            .HasConversion<VogenEfCoreConverters.UserIdEfCoreValueConverter>();

        builder.Ignore(item => item.Quantity);
        builder.Ignore(item => item.HasPrice);

        builder.HasIndex(item => new { item.ShoppingListId, item.Position });
    }
}
