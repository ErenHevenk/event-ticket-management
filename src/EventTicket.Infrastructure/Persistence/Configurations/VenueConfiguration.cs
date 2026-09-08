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

        builder.Property(venue => venue.City)
            .IsRequired()
            .HasMaxLength(VenueRules.MaxCityLength);

        builder.HasIndex(venue => venue.City);

        // The list is the guarantee, not just the message (ADR-0011): the validator answers
        // 400 with something readable, and this makes a value that skipped it impossible.
        // RESTRICT because a province is never deleted - the table is the Ministry's list -
        // and if one ever were, taking its venues with it would be the wrong answer.
        builder.HasOne(venue => venue.CityRef)
            .WithMany(city => city.Venues)
            .HasForeignKey(venue => venue.City)
            .HasPrincipalKey(city => city.Name)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(table =>
            table.HasCheckConstraint("ck_venues_capacity_positive", "capacity > 0"));
    }
}
