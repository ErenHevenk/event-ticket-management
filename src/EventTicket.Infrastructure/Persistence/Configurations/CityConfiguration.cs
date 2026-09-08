using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        // The name is the key (ADR-0210). A surrogate id would need a unique index over this
        // same column to say what the key already says, and would put a join in front of
        // every screen that shows a venue's city.
        builder.HasKey(city => city.Name);

        builder.Property(city => city.Name)
            .IsRequired()
            .HasMaxLength(VenueRules.MaxCityLength);

        builder.Property(city => city.Slug)
            .IsRequired()
            .HasMaxLength(VenueRules.MaxCityLength);

        builder.HasIndex(city => city.PlateCode).IsUnique();
        builder.HasIndex(city => city.Slug).IsUnique();

        builder.ToTable(table =>
            table.HasCheckConstraint("ck_cities_plate_code", "plate_code BETWEEN 1 AND 81"));
    }
}
