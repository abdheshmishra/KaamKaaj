using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupportEscalationReasons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "ops",
                table: "ReasonCodes",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedByUserId", "IsActive", "IsCustomerCaused", "LabelEn", "LabelNe", "ListCode", "RequiresText", "SortOrder", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 61, "needs-refund-decision", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Needs a refund decision", null, "support-escalation", false, 1, null, null },
                    { 62, "needs-manual-completion", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Needs manual completion", null, "support-escalation", false, 2, null, null },
                    { 63, "safety-concern", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Safety concern", null, "support-escalation", false, 3, null, null },
                    { 64, "needs-account-action", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Needs action on an account", null, "support-escalation", false, 4, null, null },
                    { 65, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "support-escalation", true, 5, null, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 61);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 62);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 63);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 64);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 65);
        }
    }
}
