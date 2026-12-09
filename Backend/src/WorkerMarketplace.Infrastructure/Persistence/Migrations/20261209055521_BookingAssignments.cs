using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BookingAssignments",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    MemberUserId = table.Column<long>(type: "bigint", nullable: true),
                    SlotStart = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    SlotEnd = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    AssignedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EndedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    EndReason = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingAssignments", x => x.Id);
                    table.CheckConstraint("CK_BookingAssignments_Ended", "([IsActive] = 1 AND [EndedAt] IS NULL AND [EndReason] IS NULL) OR ([IsActive] = 0 AND [EndedAt] IS NOT NULL AND [EndReason] IS NOT NULL)");
                    table.CheckConstraint("CK_BookingAssignments_EndReason", "[EndReason] IS NULL OR [EndReason] IN ('Reassigned', 'Cancelled', 'Completed')");
                    table.CheckConstraint("CK_BookingAssignments_Member", "([ProviderType] = 'Individual' AND [MemberUserId] IS NULL) OR ([ProviderType] = 'Company' AND [MemberUserId] IS NOT NULL)");
                    table.CheckConstraint("CK_BookingAssignments_ProviderType", "[ProviderType] IN ('Individual', 'Company')");
                    table.CheckConstraint("CK_BookingAssignments_Slot", "[SlotStart] < [SlotEnd]");
                    table.ForeignKey(
                        name: "FK_BookingAssignments_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingAssignments_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingAssignments_Users_AssignedByUserId",
                        column: x => x.AssignedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingAssignments_Users_MemberUserId",
                        column: x => x.MemberUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookingAssignments_AssignedByUserId",
                schema: "bkg",
                table: "BookingAssignments",
                column: "AssignedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_BookingAssignments_BookingId_Active",
                schema: "bkg",
                table: "BookingAssignments",
                column: "BookingId",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "UX_BookingAssignments_Individual_SlotStart",
                schema: "bkg",
                table: "BookingAssignments",
                columns: new[] { "ProviderId", "SlotStart" },
                unique: true,
                filter: "[IsActive] = 1 AND [ProviderType] = 'Individual'");

            migrationBuilder.CreateIndex(
                name: "UX_BookingAssignments_Member_SlotStart",
                schema: "bkg",
                table: "BookingAssignments",
                columns: new[] { "MemberUserId", "SlotStart" },
                unique: true,
                filter: "[IsActive] = 1 AND [MemberUserId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingAssignments",
                schema: "bkg");
        }
    }
}
