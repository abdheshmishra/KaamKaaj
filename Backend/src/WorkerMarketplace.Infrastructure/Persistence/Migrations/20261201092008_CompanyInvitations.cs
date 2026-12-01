using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompanyInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompanyInvitations",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyProviderId = table.Column<long>(type: "bigint", nullable: false),
                    PhoneNumber = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    TokenHash = table.Column<byte[]>(type: "varbinary(32)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    AcceptedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyInvitations", x => x.Id);
                    table.CheckConstraint("CK_CompanyInvitations_AcceptedHasUser", "[Status] <> 'Accepted' OR ([AcceptedByUserId] IS NOT NULL AND [AcceptedAt] IS NOT NULL)");
                    table.CheckConstraint("CK_CompanyInvitations_Status", "[Status] IN ('Pending', 'Accepted', 'Expired', 'Revoked')");
                    table.ForeignKey(
                        name: "FK_CompanyInvitations_Providers_CompanyProviderId",
                        column: x => x.CompanyProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyInvitations_Users_AcceptedByUserId",
                        column: x => x.AcceptedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyInvitations_AcceptedByUserId",
                schema: "prv",
                table: "CompanyInvitations",
                column: "AcceptedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyInvitations_CompanyProviderId_Status",
                schema: "prv",
                table: "CompanyInvitations",
                columns: new[] { "CompanyProviderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyInvitations_PhoneNumber_Status",
                schema: "prv",
                table: "CompanyInvitations",
                columns: new[] { "PhoneNumber", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_CompanyInvitations_CompanyProviderId_PhoneNumber_Pending",
                schema: "prv",
                table: "CompanyInvitations",
                columns: new[] { "CompanyProviderId", "PhoneNumber" },
                unique: true,
                filter: "[Status] = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "UX_CompanyInvitations_PublicId",
                schema: "prv",
                table: "CompanyInvitations",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_CompanyInvitations_TokenHash",
                schema: "prv",
                table: "CompanyInvitations",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanyInvitations",
                schema: "prv");
        }
    }
}
