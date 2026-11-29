using Cartly.Core.Aggregates.UserAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        // The DbSet is UserProfiles (Identity's DbSet is Users); the table keeps the domain's name.
        builder.ToTable("users");

        builder
            .Property(entity => entity.Id)
            .ValueGeneratedOnAdd()
            .HasVogenConversion()
            .IsRequired();

        builder
            .Property(entity => entity.Name)
            .HasVogenConversion()
            .HasMaxLength(UserName.MaxLength)
            .IsRequired();

        // Set by Postgres on insert (EF leaves the column out while the value is unset).
        builder.Property(entity => entity.CreatedAtUtc).HasDefaultValueSql("now()");

        // PhoneNumber's properties are get-only, which EF Core doesn't map by convention: they're
        // mapped here so its constructor can bind them.
        builder.OwnsOne(
            user => user.PhoneNumber,
            phone =>
            {
                phone.Property(p => p.CountryCode);
                phone.Property(p => p.Number);
                phone.Property(p => p.Extension);
            }
        );
    }
}
