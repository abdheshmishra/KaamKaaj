using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingQuotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "NewPriceDueAt",
                schema: "bkg",
                table: "Bookings",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExtraWorkFlags",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    FlaggedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ResolvedQuoteVersionId = table.Column<long>(type: "bigint", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtraWorkFlags", x => x.Id);
                    table.CheckConstraint("CK_ExtraWorkFlags_Resolved", "([ResolvedQuoteVersionId] IS NULL AND [ResolvedAt] IS NULL) OR ([ResolvedQuoteVersionId] IS NOT NULL AND [ResolvedAt] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ExtraWorkFlags_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtraWorkFlags_QuoteVersions_ResolvedQuoteVersionId",
                        column: x => x.ResolvedQuoteVersionId,
                        principalSchema: "bkg",
                        principalTable: "QuoteVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtraWorkFlags_Users_FlaggedByUserId",
                        column: x => x.FlaggedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ops",
                table: "ReasonCodes",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedByUserId", "IsActive", "IsCustomerCaused", "LabelEn", "LabelNe", "ListCode", "RequiresText", "SortOrder", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 38, "customer-ended-after-price", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "The customer ended the job instead of accepting the price", null, "system-cancel", false, 3, null, null },
                    { 39, "no-new-price", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "The provider did not send a new price in time", null, "system-cancel", false, 4, null, null },
                    { 40, "third-price-rejected", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "The customer turned down a third price", null, "system-cancel", false, 5, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_NewPriceDueAt",
                schema: "bkg",
                table: "Bookings",
                column: "NewPriceDueAt",
                filter: "[NewPriceDueAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExtraWorkFlags_BookingId",
                schema: "bkg",
                table: "ExtraWorkFlags",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtraWorkFlags_FlaggedByUserId",
                schema: "bkg",
                table: "ExtraWorkFlags",
                column: "FlaggedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtraWorkFlags_ResolvedQuoteVersionId",
                schema: "bkg",
                table: "ExtraWorkFlags",
                column: "ResolvedQuoteVersionId");

            migrationBuilder.CreateIndex(
                name: "UX_ExtraWorkFlags_PublicId",
                schema: "bkg",
                table: "ExtraWorkFlags",
                column: "PublicId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExtraWorkFlags",
                schema: "bkg");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_NewPriceDueAt",
                schema: "bkg",
                table: "Bookings");

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 38);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 39);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 40);

            migrationBuilder.DropColumn(
                name: "NewPriceDueAt",
                schema: "bkg",
                table: "Bookings");
        }
    }
}
