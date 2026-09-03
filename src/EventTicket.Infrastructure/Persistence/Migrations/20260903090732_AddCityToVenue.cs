using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCityToVenue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "city",
                table: "venues",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_venues_city",
                table: "venues",
                column: "city");

            // Every venue seeded so far is in Istanbul; this only ever touches rows that
            // predate the column, so a fresh database never runs it against anything.
            migrationBuilder.Sql("UPDATE venues SET city = 'Istanbul' WHERE city = '';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_venues_city",
                table: "venues");

            migrationBuilder.DropColumn(
                name: "city",
                table: "venues");
        }
    }
}
