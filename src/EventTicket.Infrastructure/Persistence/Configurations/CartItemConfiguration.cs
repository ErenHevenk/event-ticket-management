using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.HasKey(item => item.Id);

        builder.HasOne(item => item.User)
            .WithMany()
            .HasForeignKey(item => item.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Cascade, not Restrict: a deleted event has no cart line worth keeping, and a
        // participant should not be blocked from anything by a line pointing at nothing.
        // Tickets restrict for the opposite reason - they are a record, and a record of an
        // event that no longer exists is still a record.
        builder.HasOne(item => item.Event)
            .WithMany()
            .HasForeignKey(item => item.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        // One line per participant per event - adding an event already in the cart changes the
        // quantity. The handler checks this first so the participant gets the right answer; this
        // is the backstop that makes it true under a double submit, the same way
        // ux_waitlist_entries_event_user backstops the waitlist's own check.
        builder.HasIndex(item => new { item.UserId, item.EventId })
            .IsUnique()
            .HasDatabaseName("ux_cart_items_user_event");

        // Reading a cart is always "every line this user has, most recently touched first".
        builder.HasIndex(item => new { item.UserId, item.UpdatedDate });

        // A quantity outside the bounds is not a state any code path should be able to reach,
        // so it is refused by the database rather than only by a validator - the same treatment
        // ck_feedbacks_rating_range gives a rating.
        //
        // Built from CartRules so the model has one source of truth for the number. Note what
        // that does and does not buy: a migration bakes in the value it was generated with and
        // stays a historical record, so **changing the constant needs a new migration** - the
        // constraint does not follow it on its own.
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_cart_items_quantity_range",
            $"quantity BETWEEN {CartRules.MinQuantityPerLine} AND {CartRules.MaxQuantityPerLine}"));
    }
}
