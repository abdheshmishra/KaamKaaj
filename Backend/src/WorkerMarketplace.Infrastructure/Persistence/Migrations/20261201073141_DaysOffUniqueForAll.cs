using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DaysOffUniqueForAll : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_DaysOff_ProviderId_MemberUserId_LocalDate",
                schema: "prv",
                table: "DaysOff");

            migrationBuilder.CreateIndex(
                name: "UX_DaysOff_ProviderId_MemberUserId_LocalDate",
                schema: "prv",
                table: "DaysOff",
                columns: new[] { "ProviderId", "MemberUserId", "LocalDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_DaysOff_ProviderId_MemberUserId_LocalDate",
                schema: "prv",
                table: "DaysOff");

            migrationBuilder.CreateIndex(
                name: "UX_DaysOff_ProviderId_MemberUserId_LocalDate",
                schema: "prv",
                table: "DaysOff",
                columns: new[] { "ProviderId", "MemberUserId", "LocalDate" },
                unique: true,
                filter: "[MemberUserId] IS NOT NULL");
        }
    }
}
