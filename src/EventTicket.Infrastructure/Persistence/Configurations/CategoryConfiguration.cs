using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Persistence.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.HasKey(category => category.Id);

        builder.Property(category => category.Name)
            .IsRequired()
            .HasMaxLength(CategoryRules.MaxNameLength);

        builder.HasIndex(category => category.Name)
            .IsUnique();

        // Null for anything an Admin adds - only the shipped vocabulary carries one (ADR-0208).
        builder.Property(category => category.Slug)
            .HasMaxLength(CategoryRules.MaxSlugLength);

        // Unique among the rows that have one. A filtered index rather than a plain unique
        // index, because "no slug" is the normal case and several rows will share it.
        builder.HasIndex(category => category.Slug)
            .IsUnique()
            .HasFilter("slug IS NOT NULL")
            .HasDatabaseName("ux_categories_slug");
    }
}
