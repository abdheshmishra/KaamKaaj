using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingSlotStartIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Bookings_SlotStart",
                schema: "bkg",
                table: "Bookings",
                column: "SlotStart")
                .Annotation("SqlServer:Include", new[] { "ProviderId", "SlotEnd", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Bookings_SlotStart",
                schema: "bkg",
                table: "Bookings");
        }
    }
}
