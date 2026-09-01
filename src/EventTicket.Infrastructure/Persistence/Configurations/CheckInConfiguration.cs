using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class CheckInConfiguration : IEntityTypeConfiguration<CheckIn>
{
    public void Configure(EntityTypeBuilder<CheckIn> builder)
    {
        builder.HasKey(checkIn => checkIn.Id);

        builder.HasOne(checkIn => checkIn.Ticket)
            .WithOne(ticket => ticket.CheckIn)
            .HasForeignKey<CheckIn>(checkIn => checkIn.TicketId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(checkIn => checkIn.CheckedInByUser)
            .WithMany()
            .HasForeignKey(checkIn => checkIn.CheckedInBy)
            .OnDelete(DeleteBehavior.Restrict);

        // A ticket admits its holder once. If two scanners race, the loser hits this index
        // and gets a conflict rather than a second admission.
        builder.HasIndex(checkIn => checkIn.TicketId)
            .IsUnique();

        builder.HasIndex(checkIn => checkIn.CheckedInDate);
    }
}
