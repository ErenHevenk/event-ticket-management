using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.HasKey(ticket => ticket.Id);

        builder.Property(ticket => ticket.TicketNumber)
            .IsRequired()
            .HasMaxLength(40);

        builder.Property(ticket => ticket.QrToken)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(ticket => ticket.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(ticket => ticket.AttendeeFirstName)
            .HasMaxLength(100);

        builder.Property(ticket => ticket.AttendeeSurname)
            .HasMaxLength(100);

        builder.Property(ticket => ticket.AttendeeGender)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(ticket => ticket.AttendeeNationality)
            .HasConversion<string>()
            .HasMaxLength(30);

        // Raw, not masked - masking happens at the DTO boundary, never at rest (ADR-0019
        // decision 5). Sized for a passport rather than only a TC kimlik.
        builder.Property(ticket => ticket.AttendeeIdNumber)
            .HasMaxLength(50);

        // numeric(10,2), the same reasoning and precision as Event.Price (ADR-0020 §1) - a
        // ticket snapshots what was true when it was issued rather than joining to find out.
        builder.Property(ticket => ticket.PricePaid)
            .IsRequired()
            .HasPrecision(10, 2);

        // The xmin system column of PostgreSQL is the concurrency token. Two doors updating
        // the same ticket both send the version they read, and the second UPDATE matches
        // zero rows instead of silently overwriting the first.
        builder.Property(ticket => ticket.Version)
            .IsRowVersion();

        builder.HasOne(ticket => ticket.Event)
            .WithMany(e => e.Tickets)
            .HasForeignKey(ticket => ticket.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ticket => ticket.User)
            .WithMany(user => user.Tickets)
            .HasForeignKey(ticket => ticket.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(ticket => ticket.TicketNumber)
            .IsUnique();

        // What the door scans. Unique, and indexed because every scan looks up by it.
        builder.HasIndex(ticket => ticket.QrToken)
            .IsUnique();

        // Rule 5 used to be "at most one ticket per event" and this index made a second row
        // impossible. Registering friends replaced it with "at most ten", which a unique index
        // cannot express - the cap is now counted inside the same row lock that already guards
        // capacity (ADR-0300), not guaranteed by a constraint (ADR-0306). The index survives,
        // minus IsUnique, purely for that count query's performance - it is the same
        // (event_id, user_id, status <> 'Cancelled') shape a personal-cap count filters on.
        builder.HasIndex(ticket => new { ticket.EventId, ticket.UserId })
            .HasFilter("status <> 'Cancelled'")
            .HasDatabaseName("ix_tickets_event_user_active");

        // Capacity counting and the dashboard both group by (event, status).
        builder.HasIndex(ticket => new { ticket.EventId, ticket.Status });

        // My tickets grouping "these were one purchase" (#108) looks these up together;
        // sparse in practice since it is null on every free-registration ticket.
        builder.HasIndex(ticket => ticket.PurchaseId);

        builder.ToTable(table =>
            table.HasCheckConstraint("ck_tickets_price_paid_not_negative", "price_paid >= 0"));
    }
}
