using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketPriceSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "price_paid",
                table: "tickets",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "purchase_id",
                table: "tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_tickets_purchase_id",
                table: "tickets",
                column: "purchase_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tickets_price_paid_not_negative",
                table: "tickets",
                sql: "price_paid >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_tickets_purchase_id",
                table: "tickets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tickets_price_paid_not_negative",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "price_paid",
                table: "tickets");

            migrationBuilder.DropColumn(
                name: "purchase_id",
                table: "tickets");
        }
    }
}
