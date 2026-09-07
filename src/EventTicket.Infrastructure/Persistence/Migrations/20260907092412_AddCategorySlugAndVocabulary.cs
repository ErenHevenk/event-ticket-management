using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCategorySlugAndVocabulary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "slug",
                table: "categories",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_categories_slug",
                table: "categories",
                column: "slug",
                unique: true,
                filter: "slug IS NOT NULL");

            // The vocabulary swap from ADR-0020 section 8, for databases that already have the
            // founding four. A fresh one gets all ten from the seeder instead.
            //
            // Three steps rather than a delete-and-insert, because events point at categories
            // with ON DELETE RESTRICT and some of those rows are in use. A migration that
            // assumes it can clear the table fails on exactly the databases that matter.

            // 1. Anything already named as one of ours becomes one of ours. `Sports` survives
            //    the swap by name, keeps its id, and keeps every event pointing at it.
            migrationBuilder.Sql(
                """
                UPDATE categories AS c
                SET slug = v.slug
                FROM (VALUES
                    ('stand-up', 'Stand-up'), ('festival', 'Festival'), ('concert', 'Concert'),
                    ('nature-walk', 'Nature walk'), ('theatre', 'Theatre'), ('workshop', 'Workshop'),
                    ('sports', 'Sports'), ('exhibition', 'Exhibition'), ('cinema', 'Cinema'),
                    ('conference', 'Conference')
                ) AS v(slug, name)
                WHERE c.name = v.name AND c.slug IS NULL;
                """);

            // 2. Insert the rest. uuidv7() rather than gen_random_uuid() so these sort with
            //    every other key in the schema (ADR-0003); PostgreSQL 18 has it natively.
            migrationBuilder.Sql(
                """
                INSERT INTO categories (id, name, slug)
                SELECT uuidv7(), v.name, v.slug
                FROM (VALUES
                    ('stand-up', 'Stand-up'), ('festival', 'Festival'), ('concert', 'Concert'),
                    ('nature-walk', 'Nature walk'), ('theatre', 'Theatre'), ('workshop', 'Workshop'),
                    ('sports', 'Sports'), ('exhibition', 'Exhibition'), ('cinema', 'Cinema'),
                    ('conference', 'Conference')
                ) AS v(slug, name)
                WHERE NOT EXISTS (
                    SELECT 1 FROM categories c WHERE c.slug = v.slug OR c.name = v.name
                );
                """);

            // 3. Retire the founding names that are not in the new vocabulary - but only where
            //    nothing points at them. A category with events keeps its rows and simply has no
            //    slug, which is what ADR-0208 says an unshipped category is: shown as typed, in
            //    one language. Deleting it would either fail on the foreign key or take somebody
            //    else's events with it.
            migrationBuilder.Sql(
                """
                DELETE FROM categories AS c
                WHERE c.slug IS NULL
                  AND c.name IN ('Software', 'Music', 'Business')
                  AND NOT EXISTS (SELECT 1 FROM events AS e WHERE e.category_id = c.id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_categories_slug",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "slug",
                table: "categories");
        }
    }
}
