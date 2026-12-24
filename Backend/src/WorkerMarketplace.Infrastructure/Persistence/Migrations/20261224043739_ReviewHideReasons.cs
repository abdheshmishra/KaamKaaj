using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReviewHideReasons : Migration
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
                    { 66, "personal-information", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Contains personal information", null, "review-hide", false, 1, null, null },
                    { 67, "abusive-language", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Abusive or hateful language", null, "review-hide", false, 2, null, null },
                    { 68, "fake-or-spam", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Fake or spam", null, "review-hide", false, 3, null, null },
                    { 69, "not-about-the-job", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Not about the job", null, "review-hide", false, 4, null, null },
                    { 70, "off-platform-payment", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Asks to pay outside the app", null, "review-hide", false, 5, null, null },
                    { 71, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "review-hide", true, 6, null, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 66);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 67);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 68);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 69);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 70);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 71);
        }
    }
}
