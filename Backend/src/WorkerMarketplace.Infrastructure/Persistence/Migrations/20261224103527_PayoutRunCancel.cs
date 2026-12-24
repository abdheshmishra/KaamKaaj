using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PayoutRunCancel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PayoutRuns_Period",
                schema: "pay",
                table: "PayoutRuns");

            migrationBuilder.CreateIndex(
                name: "UX_PayoutRuns_Period",
                schema: "pay",
                table: "PayoutRuns",
                columns: new[] { "PeriodStart", "PeriodEnd" },
                unique: true,
                filter: "[Status] <> 'Cancelled'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PayoutRuns_Period",
                schema: "pay",
                table: "PayoutRuns");

            migrationBuilder.CreateIndex(
                name: "UX_PayoutRuns_Period",
                schema: "pay",
                table: "PayoutRuns",
                columns: new[] { "PeriodStart", "PeriodEnd" },
                unique: true);
        }
    }
}
