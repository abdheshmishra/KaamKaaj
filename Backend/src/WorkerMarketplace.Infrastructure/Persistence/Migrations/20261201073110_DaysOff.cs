using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DaysOff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DaysOff",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    MemberUserId = table.Column<long>(type: "bigint", nullable: true),
                    LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DaysOff", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DaysOff_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DaysOff_Users_MemberUserId",
                        column: x => x.MemberUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DaysOff_MemberUserId",
                schema: "prv",
                table: "DaysOff",
                column: "MemberUserId");

            migrationBuilder.CreateIndex(
                name: "UX_DaysOff_ProviderId_MemberUserId_LocalDate",
                schema: "prv",
                table: "DaysOff",
                columns: new[] { "ProviderId", "MemberUserId", "LocalDate" },
                unique: true,
                filter: "[MemberUserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_DaysOff_PublicId",
                schema: "prv",
                table: "DaysOff",
                column: "PublicId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DaysOff",
                schema: "prv");
        }
    }
}
