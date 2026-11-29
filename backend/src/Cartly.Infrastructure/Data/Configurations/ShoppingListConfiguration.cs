using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class ShoppingListConfiguration : IEntityTypeConfiguration<ShoppingList>
{
    public void Configure(EntityTypeBuilder<ShoppingList> builder)
    {
        builder.ToTable("shopping_lists");

        // The application makes the ids (UUIDv7), so EF must not treat a set id as an existing row.
        builder.Property(list => list.Id).ValueGeneratedNever().HasVogenConversion();

        // Deleting a user deletes the lists they own.
        builder.Property(list => list.OwnerId).HasVogenConversion().IsRequired();
        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(list => list.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .Property(list => list.Name)
            .HasVogenConversion()
            .HasMaxLength(ShoppingListName.MaxLength)
            .IsRequired();
        builder
            .Property(list => list.Store)
            .HasConversion<VogenEfCoreConverters.StoreNameEfCoreValueConverter>()
            .HasMaxLength(StoreName.MaxLength);
        builder.Property(list => list.Currency).IsRequired();
        builder.Property(list => list.BudgetAmount).HasPrecision(12, 2);
        builder.Property(list => list.Status).IsRequired();
        builder
            .Property(list => list.CompletedBy)
            .HasConversion<VogenEfCoreConverters.UserIdEfCoreValueConverter>();

        // Postgres' xmin: the version of the whole aggregate, because every change touches this
        // row (ADR 020). EF checks it on every update and reads the new one back.
        builder.Property(list => list.Version).IsRowVersion();

        builder.Ignore(list => list.Budget);
        builder.Ignore(list => list.Totals);

        builder
            .HasMany(list => list.Items)
            .WithOne()
            .HasForeignKey(item => item.ShoppingListId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(list => list.Items).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder
            .HasMany(list => list.Members)
            .WithOne()
            .HasForeignKey(member => member.ShoppingListId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(list => list.Members).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(list => new { list.OwnerId, list.Status });
    }
}
