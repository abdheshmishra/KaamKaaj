using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BookingOtps",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    Purpose = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CodeEncrypted = table.Column<byte[]>(type: "varbinary(128)", maxLength: 128, nullable: false),
                    CodeHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    AttemptCount = table.Column<byte>(type: "tinyint", nullable: false),
                    MaxAttempts = table.Column<byte>(type: "tinyint", nullable: false),
                    ConsumedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ConsumedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    InvalidatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingOtps", x => x.Id);
                    table.CheckConstraint("CK_BookingOtps_Attempts", "[AttemptCount] <= [MaxAttempts]");
                    table.CheckConstraint("CK_BookingOtps_Purpose", "[Purpose] IN ('Arrival', 'Completion')");
                    table.ForeignKey(
                        name: "FK_BookingOtps_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingOtps_Users_ConsumedByUserId",
                        column: x => x.ConsumedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookingOtps_ConsumedByUserId",
                schema: "bkg",
                table: "BookingOtps",
                column: "ConsumedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_BookingOtps_BookingId_Purpose_Live",
                schema: "bkg",
                table: "BookingOtps",
                columns: new[] { "BookingId", "Purpose" },
                unique: true,
                filter: "[ConsumedAt] IS NULL AND [InvalidatedAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingOtps",
                schema: "bkg");
        }
    }
}
