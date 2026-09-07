using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The default is the backfill, and it is the whole reason this migration is safe:
            // every event that existed before tickets were sold was free, so 0 is true of every
            // row rather than a placeholder standing in for one. That is what keeps registration
            // working exactly as it does today, instead of "we added payments" turning into "we
            // broke registering" - ADR-0020 section 3. A nullable column would have meant "we do
            // not know the price", which is not true of anything in this table.
            migrationBuilder.AddColumn<decimal>(
                name: "price",
                table: "events",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_price_not_negative",
                table: "events",
                sql: "price >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_events_price_not_negative",
                table: "events");

            migrationBuilder.DropColumn(
                name: "price",
                table: "events");
        }
    }
}
