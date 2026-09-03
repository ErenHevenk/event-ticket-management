using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> builder)
    {
        builder.HasKey(entry => entry.Id);

        builder.HasOne(entry => entry.Event)
            .WithMany()
            .HasForeignKey(entry => entry.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(entry => entry.User)
            .WithMany()
            .HasForeignKey(entry => entry.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One waitlist seat per participant per event - the handler check's backstop, the
        // same way ux_tickets_event_user_active backstops Rule 5.
        builder.HasIndex(entry => new { entry.EventId, entry.UserId })
            .IsUnique()
            .HasDatabaseName("ux_waitlist_entries_event_user");

        // The FIFO promotion lookup groups by event and orders by when each entry joined.
        builder.HasIndex(entry => new { entry.EventId, entry.CreatedDate });
    }
}
