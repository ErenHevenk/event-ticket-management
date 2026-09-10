using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(250);

        builder.Property(e => e.Description)
            .HasMaxLength(8000);

        // Both photographs are required (ADR-0212). The column is NOT NULL, so a row without
        // one cannot exist - which is the point: a card with nothing to show is a hole in the
        // catalogue, and the cheapest moment to say so is before the table fills up.
        builder.Property(e => e.CoverImageUrl)
            .IsRequired()
            .HasMaxLength(EventRules.MaxImageUrlLength);

        builder.Property(e => e.PosterImageUrl)
            .IsRequired()
            .HasMaxLength(EventRules.MaxImageUrlLength);

        builder.Property(e => e.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        // Long enough for an Admin to say what is wrong, short enough that the column is not
        // a second description field. Written only by the reject endpoint (Intern 4).
        builder.Property(e => e.RejectionReason)
            .HasMaxLength(EventRules.MaxRejectionReasonLength);

        builder.HasOne(e => e.Organizer)
            .WithMany(user => user.OrganizedEvents)
            .HasForeignKey(e => e.OrganizerId)
            // An organizer with events behind them cannot simply vanish; deactivate instead.
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Venue)
            .WithMany(venue => venue.Events)
            .HasForeignKey(e => e.VenueId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Category)
            .WithMany(category => category.Events)
            .HasForeignKey(e => e.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // The participant-facing list filters on status and sorts by start date.
        builder.HasIndex(e => new { e.Status, e.StartDate });

        // The organizer's own-events screen.
        builder.HasIndex(e => e.OrganizerId);

        // Venue double-booking is checked by querying this range, so the lookup is indexed.
        builder.HasIndex(e => new { e.VenueId, e.StartDate });

        // numeric(10,2), never a floating-point type: money that does not add up exactly is a
        // bug that only ever surfaces in a total somebody else has to reconcile (ADR-0020 §1).
        // Ten digits is a price no event will reach and two is what a lira has.
        builder.Property(e => e.Price)
            .IsRequired()
            .HasPrecision(10, 2);

        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_events_capacity_positive", "capacity > 0");
            // Zero is legal and means free, so this is >= where capacity's is >.
            table.HasCheckConstraint("ck_events_price_not_negative", "price >= 0");
            table.HasCheckConstraint("ck_events_end_after_start", "end_date > start_date");
            table.HasCheckConstraint(
                "ck_events_registration_window",
                "registration_end_date > registration_start_date");
        });
    }
}
