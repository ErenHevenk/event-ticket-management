using EventTicket.Domain.Entities;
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
            .HasMaxLength(200);

        builder.Property(venue => venue.Address)
            .IsRequired()
            .HasMaxLength(500);

        builder.ToTable(table =>
            table.HasCheckConstraint("ck_venues_capacity_positive", "capacity > 0"));
    }
}
