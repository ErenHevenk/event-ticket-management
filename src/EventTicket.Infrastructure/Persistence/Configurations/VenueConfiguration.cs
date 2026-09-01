using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class VenueConfiguration : IEntityTypeConfiguration<Venue>
{
    public void Configure(EntityTypeBuilder<Venue> builder)
    {
        builder.HasKey(venue => venue.Id);

        builder.Property(venue => venue.Name)
            .IsRequired()
            .HasMaxLength(VenueRules.MaxNameLength);

        builder.Property(venue => venue.Address)
            .IsRequired()
            .HasMaxLength(VenueRules.MaxAddressLength);

        builder.ToTable(table =>
            table.HasCheckConstraint("ck_venues_capacity_positive", "capacity > 0"));
    }
}
