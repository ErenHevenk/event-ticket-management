using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventPhotographs : Migration
    {
        /// <summary>
        /// An event carries two photographs instead of one (ADR-0212). This half moves the
        /// columns; the next migration constrains them.
        ///
        /// Hand-corrected in one place: "dotnet ef migrations add" matched the removed
        /// ImageUrl to PosterImageUrl and scaffolded cover_image_url as the new column. It has
        /// no way to know which of two new properties a renamed one became, and it picked the
        /// wrong one - every URL an organizer has typed would have ended up filed as the
        /// poster. The single photograph the page showed across the top is the cover.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "image_url",
                table: "events",
                newName: "cover_image_url");

            // Nullable here, NOT NULL in the next migration. It cannot be both in one step: no
            // existing row has a poster, and the only way to fill one in is to have the column
            // to fill. A migration that adds the column and demands it in the same breath can
            // never be satisfied on a database that already holds events - see RequireEventPhotographs.
            migrationBuilder.AddColumn<string>(
                name: "poster_image_url",
                table: "events",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "poster_image_url",
                table: "events");

            migrationBuilder.RenameColumn(
                name: "cover_image_url",
                table: "events",
                newName: "image_url");
        }
    }
}
