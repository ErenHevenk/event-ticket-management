using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RequireEventPhotographs : Migration
    {
        /// <summary>
        /// Both photographs become NOT NULL (ADR-0212).
        ///
        /// Hand-written, because what was scaffolded satisfied NOT NULL with defaultValue: ""
        /// on both columns. That is worse than failing. An empty string passes the constraint
        /// while breaking the rule the constraint exists to state, and what reaches the page is
        /// an img with an empty src - a broken picture, on a database that reports itself
        /// healthy, with nothing anywhere to say who emptied it. A required photograph nobody
        /// supplied is not an empty string; it is a row that needs a decision from a person.
        ///
        /// So this refuses instead, and names the rows. The same shape as the cities migration
        /// (ADR-0210): a migration that assumes it can ignore existing rows fails on exactly
        /// the databases that matter.
        ///
        /// Separate from AddEventPhotographs on purpose. Together they could never be
        /// satisfied on a database that already holds events: the guard wants a poster on every
        /// row, and the only place to put one is a column the same migration is adding, inside
        /// a transaction that its own failure rolls back. Split, the refusal is something an
        /// operator can act on - the column is there, an UPDATE fills it, migrating again
        /// succeeds. On an empty events table both run straight through and this costs nothing,
        /// which is the case #195 was written for.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DO $guard$
                DECLARE offenders text;
                BEGIN
                    SELECT string_agg(quote_literal(title), ', ' ORDER BY title)
                    INTO offenders
                    FROM events
                    WHERE cover_image_url IS NULL OR btrim(cover_image_url) = ''
                       OR poster_image_url IS NULL OR btrim(poster_image_url) = '';

                    IF offenders IS NOT NULL THEN
                        RAISE EXCEPTION
                            'Cannot require a photograph on every event: % still lack a cover or a poster. Give each one a URL (UPDATE events SET cover_image_url = ..., poster_image_url = ... WHERE ...), then migrate again - see ADR-0212.',
                            offenders;
                    END IF;
                END $guard$;
                """);

            // No defaultValue: past the guard every row already has both.
            migrationBuilder.AlterColumn<string>(
                name: "cover_image_url",
                table: "events",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "poster_image_url",
                table: "events",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "poster_image_url",
                table: "events",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: false);

            migrationBuilder.AlterColumn<string>(
                name: "cover_image_url",
                table: "events",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: false);
        }
    }
}
