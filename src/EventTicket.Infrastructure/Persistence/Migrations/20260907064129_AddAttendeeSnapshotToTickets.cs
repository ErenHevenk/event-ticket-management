using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendeeSnapshotToTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_tickets_event_user_active",
                table: "tickets");

            migrationBuilder.AddColumn<DateOnly>(
                name: "attendee_date_of_birth",
                table: "tickets",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attendee_first_name",
                table: "tickets",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attendee_gender",
                table: "tickets",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attendee_id_number",
                table: "tickets",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attendee_nationality",
                table: "tickets",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attendee_surname",
                table: "tickets",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_tickets_event_user_active",
                table: "tickets",
                columns: new[] { "event_id", "user_id" },
                filter: "status <> 'Cancelled'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tickets_event_user_active",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "attendee_date_of_birth",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "attendee_first_name",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "attendee_gender",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "attendee_id_number",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "attendee_nationality",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "attendee_surname",
                table: "tickets");

            migrationBuilder.CreateIndex(
                name: "ux_tickets_event_user_active",
                table: "tickets",
                columns: new[] { "event_id", "user_id" },
                unique: true,
                filter: "status <> 'Cancelled'");
        }
    }
}
