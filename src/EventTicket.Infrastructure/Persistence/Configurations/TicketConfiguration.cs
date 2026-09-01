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

        // Rule 5, enforced by the database rather than by a read-then-write race: a user may
        // hold at most one ticket per event that still occupies a seat. Handing a ticket back
        // frees both the seat and the right to register again.
        builder.HasIndex(ticket => new { ticket.EventId, ticket.UserId })
            .IsUnique()
            .HasFilter("status <> 'Cancelled'")
            .HasDatabaseName("ux_tickets_event_user_active");

        // Capacity counting and the dashboard both group by (event, status).
        builder.HasIndex(ticket => new { ticket.EventId, ticket.Status });
    }
}
