using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class FeedbackConfiguration : IEntityTypeConfiguration<Feedback>
{
    public void Configure(EntityTypeBuilder<Feedback> builder)
    {
        builder.HasKey(feedback => feedback.Id);

        builder.Property(feedback => feedback.Comment)
            .HasMaxLength(FeedbackRules.MaxCommentLength);

        builder.HasOne(feedback => feedback.Event)
            .WithMany(e => e.Feedbacks)
            .HasForeignKey(feedback => feedback.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(feedback => feedback.User)
            .WithMany(user => user.Feedbacks)
            .HasForeignKey(feedback => feedback.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One review per participant per event. The handler checks first so the caller gets
        // a 409, but this index is the guarantee - two submits racing cannot both win.
        builder.HasIndex(feedback => new { feedback.EventId, feedback.UserId })
            .IsUnique();

        // The stars are constrained here too, not only in the validator, so a row written by
        // a migration, a seeder or psql cannot sit outside the range either.
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_feedbacks_rating_range",
            $"rating >= {FeedbackRules.MinRating} AND rating <= {FeedbackRules.MaxRating}"));
    }
}
