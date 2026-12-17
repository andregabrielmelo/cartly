using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class ShoppingListInvitationConfiguration : IEntityTypeConfiguration<ShoppingListInvitation>
{
    public void Configure(EntityTypeBuilder<ShoppingListInvitation> builder)
    {
        builder.ToTable("shopping_list_invitations");

        builder.HasKey(link => new { link.ShoppingListId, link.InvitationId });
        builder.Property(link => link.ShoppingListId).HasVogenConversion();
        builder.Property(link => link.InvitationId).HasVogenConversion();

        // The link means nothing without its invitation.
        builder
            .HasOne<Invitation>()
            .WithMany()
            .HasForeignKey(link => link.InvitationId)
            .OnDelete(DeleteBehavior.Cascade);

        // An invitation opens one list, which is found by it.
        builder.HasIndex(link => link.InvitationId).IsUnique();
    }
}
