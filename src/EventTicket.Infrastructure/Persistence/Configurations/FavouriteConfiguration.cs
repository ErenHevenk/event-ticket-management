using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class FavouriteConfiguration : IEntityTypeConfiguration<Favourite>
{
    public void Configure(EntityTypeBuilder<Favourite> builder)
    {
        builder.HasKey(favourite => favourite.Id);

        builder.HasOne(favourite => favourite.User)
            .WithMany()
            .HasForeignKey(favourite => favourite.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cascade, not Restrict: a deleted event has no favourite worth keeping, and a
        // participant should not be blocked from anything by a row pointing at nothing - the
        // same reasoning ux_cart_items_user_event's own configuration gives, and for the same
        // reason tickets restrict instead: a favourite is not a record of anything that
        // happened, it is a standing preference about an event that still has to exist.
        builder.HasOne(favourite => favourite.Event)
            .WithMany()
            .HasForeignKey(favourite => favourite.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        // One favourite per participant per event - the handler's own check is what a
        // participant sees; this is the backstop that makes it true under a double submit
        // (two taps on the heart from a slow connection), the same shape
        // ux_waitlist_entries_event_user and ux_cart_items_user_event already back their own
        // handlers with.
        builder.HasIndex(favourite => new { favourite.UserId, favourite.EventId })
            .IsUnique()
            .HasDatabaseName("ux_favourites_user_event");

        // My favourites reads as "everything this user has, most recently favourited first".
        builder.HasIndex(favourite => new { favourite.UserId, favourite.CreatedDate });
    }
}
