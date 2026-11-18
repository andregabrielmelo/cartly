using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class ShoppingListMemberConfiguration : IEntityTypeConfiguration<ShoppingListMember>
{
    public void Configure(EntityTypeBuilder<ShoppingListMember> builder)
    {
        builder.ToTable("shopping_list_members");

        builder.HasKey(member => new { member.ShoppingListId, member.UserId });
        builder.Property(member => member.ShoppingListId).HasVogenConversion();
        builder.Property(member => member.UserId).HasVogenConversion();
        builder.Property(member => member.Role).IsRequired();

        // Deleting a user takes them off every list shared with them.
        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(member => member.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // "Lists shared with me".
        builder.HasIndex(member => member.UserId);
    }
}
