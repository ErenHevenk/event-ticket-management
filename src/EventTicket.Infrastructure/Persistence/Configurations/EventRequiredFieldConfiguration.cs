using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class EventRequiredFieldConfiguration : IEntityTypeConfiguration<EventRequiredField>
{
    public void Configure(EntityTypeBuilder<EventRequiredField> builder)
    {
        // The natural key is the row. It is also the rule that an event cannot ask for the
        // same detail twice, which is why there is no surrogate id and no second index
        // repeating these two columns.
        builder.HasKey(required => new { required.EventId, required.Field });

        builder.Property(required => required.Field)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.HasOne(required => required.Event)
            .WithMany(@event => @event.RequiredFields)
            .HasForeignKey(required => required.EventId)
            // The selection is part of the event, not a record of anything that happened to
            // it. An event that goes takes its own answer to "what did this ask for" with it.
            .OnDelete(DeleteBehavior.Cascade);
    }
}
