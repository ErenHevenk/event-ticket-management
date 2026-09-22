using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(user => user.Id);

        builder.Property(user => user.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(user => user.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(user => user.PasswordHash)
            .IsRequired()
            .HasMaxLength(512);

        builder.Property(user => user.Role)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(user => user.Gender)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(user => user.Nationality)
            .HasConversion<string>()
            .HasMaxLength(30);

        // A national ID or passport number - long enough for either, never returned in full.
        builder.Property(user => user.NationalIdNumber)
            .HasMaxLength(50);

        builder.Property(user => user.OrganizationName)
            .HasMaxLength(200);

        builder.Property(user => user.Phone)
            .HasMaxLength(30);

        builder.Property(user => user.IsApproved)
            .IsRequired()
            .HasDefaultValue(true);

        // One account per address. Registration lower-cases with the invariant culture
        // before it gets here, so this index is what actually enforces uniqueness.
        builder.HasIndex(user => user.Email)
            .IsUnique();
    }
}
