using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class ListInvitationConfiguration : IEntityTypeConfiguration<ListInvitation>
{
    public void Configure(EntityTypeBuilder<ListInvitation> builder)
    {
        builder.ToTable("list_invitations");

        builder.Property(invitation => invitation.Id).ValueGeneratedNever().HasVogenConversion();
        builder.Property(invitation => invitation.ShoppingListId).HasVogenConversion().IsRequired();
        builder.Property(invitation => invitation.InvitedBy).HasVogenConversion().IsRequired();
        builder
            .Property(invitation => invitation.InviteeEmail)
            .HasConversion(email => email!.Address, address => EmailAddress.Create(address))
            .HasMaxLength(EmailAddress.MaxLength);

        // Only the token's SHA-256 hash is stored; it's how an invitation is found.
        builder.Property(invitation => invitation.TokenHash).HasMaxLength(32).IsRequired();
        builder.HasIndex(invitation => invitation.TokenHash).IsUnique();

        // The invitation's version: two people racing for the last use of a token conflict
        // (ADRs 021 and 024).
        builder.Property(invitation => invitation.Version).IsConcurrencyToken();

        // Deleting the list makes its invitations useless at once.
        builder
            .HasOne<ShoppingList>()
            .WithMany()
            .HasForeignKey(invitation => invitation.ShoppingListId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
