using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(log => log.Id);

        builder.Property(log => log.Action)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(log => log.EntityName)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasOne(log => log.User)
            .WithMany()
            .HasForeignKey(log => log.UserId)
            // The trail outlives the account it describes.
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(log => log.CreatedDate);

        builder.HasIndex(log => new { log.EntityName, log.EntityId });
    }
}
