using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.ValueObjects;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        builder.ToTable("invitations");

        builder.Property(invitation => invitation.Id).ValueGeneratedNever().HasVogenConversion();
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

        // Deleting a user deletes the invitations they made, as it deletes their lists.
        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(invitation => invitation.InvitedBy)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
