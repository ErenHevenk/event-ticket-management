using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventRequiredFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "event_required_fields",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event_required_fields", x => new { x.event_id, x.field });
                    table.ForeignKey(
                        name: "fk_event_required_fields_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Every event that already exists collects the two names, because every event
            // does - see AttendeeFieldRules.AlwaysCollected. Without this an event written
            // before this migration answers with an empty set, and EventDetailDto says the
            // set is never empty.
            migrationBuilder.Sql(
                """
                INSERT INTO event_required_fields (event_id, field)
                SELECT id, 'FirstName' FROM events
                UNION ALL
                SELECT id, 'Surname' FROM events;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_required_fields");
        }
    }
}
