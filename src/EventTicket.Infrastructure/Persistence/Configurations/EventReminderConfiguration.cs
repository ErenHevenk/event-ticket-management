using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class EventReminderConfiguration : IEntityTypeConfiguration<EventReminder>
{
    public void Configure(EntityTypeBuilder<EventReminder> builder)
    {
        builder.HasKey(reminder => reminder.Id);

        builder.HasOne(reminder => reminder.User)
            .WithMany()
            .HasForeignKey(reminder => reminder.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cascade, the same split favourites and cart_items make: a reminder about an event
        // that no longer exists is not a record anybody needs.
        builder.HasOne(reminder => reminder.Event)
            .WithMany()
            .HasForeignKey(reminder => reminder.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        // The at-most-once guarantee itself (ADR-0213). The scheduler's own "already reminded"
        // check is what a single instance relies on; this is what holds when two instances -
        // or a restart mid-run - claim the same reminder at the same moment, because only one
        // insert can win and the loser sends nothing. The start date is part of the key so a
        // rescheduled event is a new reminder rather than a duplicate of the old one.
        builder.HasIndex(reminder => new { reminder.EventId, reminder.UserId, reminder.EventStartDate })
            .IsUnique()
            .HasDatabaseName("ux_event_reminders_event_user_start");
    }
}
