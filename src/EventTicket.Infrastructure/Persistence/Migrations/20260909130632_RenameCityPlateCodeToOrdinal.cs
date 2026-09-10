using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameCityPlateCodeToOrdinal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_cities_plate_code",
                table: "cities");

            migrationBuilder.RenameColumn(
                name: "plate_code",
                table: "cities",
                newName: "ordinal");

            migrationBuilder.RenameIndex(
                name: "ix_cities_plate_code",
                table: "cities",
                newName: "ix_cities_ordinal");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cities_ordinal",
                table: "cities",
                sql: "ordinal BETWEEN 1 AND 81");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_cities_ordinal",
                table: "cities");

            migrationBuilder.RenameColumn(
                name: "ordinal",
                table: "cities",
                newName: "plate_code");

            migrationBuilder.RenameIndex(
                name: "ix_cities_ordinal",
                table: "cities",
                newName: "ix_cities_plate_code");

            migrationBuilder.AddCheckConstraint(
                name: "ck_cities_plate_code",
                table: "cities",
                sql: "plate_code BETWEEN 1 AND 81");
        }
    }
}
