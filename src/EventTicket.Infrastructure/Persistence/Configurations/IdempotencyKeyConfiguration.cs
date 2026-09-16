using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class IdempotencyKeyConfiguration : IEntityTypeConfiguration<IdempotencyKey>
{
    public void Configure(EntityTypeBuilder<IdempotencyKey> builder)
    {
        builder.HasKey(key => key.Id);

        builder.Property(key => key.RequestName)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(key => key.Key)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(key => key.RequestHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(key => key.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The claim itself: one caller cannot hold two in-flight rows under the same key for
        // the same kind of request. Racing this is exactly the point - see ADR-0313.
        builder.HasIndex(key => new { key.UserId, key.RequestName, key.Key })
            .IsUnique();
    }
}
