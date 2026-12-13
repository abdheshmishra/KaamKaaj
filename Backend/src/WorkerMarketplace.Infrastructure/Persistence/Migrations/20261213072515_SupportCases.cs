using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupportCases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "trs");

            migrationBuilder.CreateSequence(
                name: "CaseNumberSeq",
                schema: "trs",
                startValue: 1001L);

            migrationBuilder.CreateTable(
                name: "Cases",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Type = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CategoryReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    BookingId = table.Column<long>(type: "bigint", nullable: true),
                    RaisedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    RaisedByRole = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    AgainstUserId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    AssignedToUserId = table.Column<long>(type: "bigint", nullable: true),
                    AssignedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    AssignedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    FirstResponseDueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ResolutionDueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    FirstRespondedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    EscalatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    InfoRequestDueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cases", x => x.Id);
                    table.CheckConstraint("CK_Cases_Booking", "([Type] = 'ContactSupport' AND [BookingId] IS NULL) OR ([Type] <> 'ContactSupport' AND [BookingId] IS NOT NULL)");
                    table.CheckConstraint("CK_Cases_RaisedByRole", "[RaisedByRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member', 'Support', 'Admin', 'System')");
                    table.CheckConstraint("CK_Cases_Status", "[Status] IN ('Open', 'UnderReview', 'AwaitingInformation', 'Resolved', 'Rejected')");
                    table.CheckConstraint("CK_Cases_Type", "[Type] IN ('Complaint', 'Dispute', 'ContactSupport', 'CompletionFollowUp', 'NoShow')");
                    table.ForeignKey(
                        name: "FK_Cases_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cases_ReasonCodes_CategoryReasonCodeId",
                        column: x => x.CategoryReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cases_Users_AgainstUserId",
                        column: x => x.AgainstUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cases_Users_AssignedByUserId",
                        column: x => x.AssignedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cases_Users_AssignedToUserId",
                        column: x => x.AssignedToUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cases_Users_RaisedByUserId",
                        column: x => x.RaisedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CaseMessages",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<long>(type: "bigint", nullable: false),
                    AuthorUserId = table.Column<long>(type: "bigint", nullable: true),
                    Visibility = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    FileId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseMessages", x => x.Id);
                    table.CheckConstraint("CK_CaseMessages_Content", "[Body] IS NOT NULL OR [FileId] IS NOT NULL");
                    table.CheckConstraint("CK_CaseMessages_Visibility", "[Visibility] IN ('Parties', 'Internal')");
                    table.ForeignKey(
                        name: "FK_CaseMessages_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "trs",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseMessages_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "fil",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseMessages_Users_AuthorUserId",
                        column: x => x.AuthorUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CaseMessages_AuthorUserId",
                schema: "trs",
                table: "CaseMessages",
                column: "AuthorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseMessages_CaseId_CreatedAt",
                schema: "trs",
                table: "CaseMessages",
                columns: new[] { "CaseId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CaseMessages_FileId",
                schema: "trs",
                table: "CaseMessages",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "UX_CaseMessages_PublicId",
                schema: "trs",
                table: "CaseMessages",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cases_AgainstUserId",
                schema: "trs",
                table: "Cases",
                column: "AgainstUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_AssignedByUserId",
                schema: "trs",
                table: "Cases",
                column: "AssignedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_AssignedToUserId",
                schema: "trs",
                table: "Cases",
                column: "AssignedToUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_BookingId",
                schema: "trs",
                table: "Cases",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_CategoryReasonCodeId",
                schema: "trs",
                table: "Cases",
                column: "CategoryReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_RaisedByUserId",
                schema: "trs",
                table: "Cases",
                column: "RaisedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_Status_AssignedToUserId",
                schema: "trs",
                table: "Cases",
                columns: new[] { "Status", "AssignedToUserId" });

            migrationBuilder.CreateIndex(
                name: "UX_Cases_CaseNumber",
                schema: "trs",
                table: "Cases",
                column: "CaseNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Cases_PublicId",
                schema: "trs",
                table: "Cases",
                column: "PublicId",
                unique: true);

            // Append-only table: a trigger rejects DELETE and changes to protected columns.
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [trs].[TR_CaseMessages_AppendOnly] ON [trs].[CaseMessages] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''trs.CaseMessages is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([PublicId]) OR UPDATE([CaseId]) OR UPDATE([AuthorUserId]) OR UPDATE([Visibility]) OR UPDATE([Body]) OR UPDATE([FileId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''trs.CaseMessages is append-only: rows cannot be changed.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [trs].[TR_CaseMessages_AppendOnly];");

            migrationBuilder.DropTable(
                name: "CaseMessages",
                schema: "trs");

            migrationBuilder.DropTable(
                name: "Cases",
                schema: "trs");

            migrationBuilder.DropSequence(
                name: "CaseNumberSeq",
                schema: "trs");
        }
    }
}
