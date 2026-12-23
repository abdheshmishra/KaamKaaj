using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Chat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Conversations",
                schema: "com",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Conversations_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Messages",
                schema: "com",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConversationId = table.Column<long>(type: "bigint", nullable: false),
                    SenderUserId = table.Column<long>(type: "bigint", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    FileId = table.Column<long>(type: "bigint", nullable: true),
                    ClientMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReportedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ReportReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    ReportNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Messages", x => x.Id);
                    table.CheckConstraint("CK_Messages_Content", "[Body] IS NOT NULL OR [FileId] IS NOT NULL");
                    table.CheckConstraint("CK_Messages_Report", "([ReportedAt] IS NULL AND [ReportedByUserId] IS NULL AND [ReportReasonCodeId] IS NULL) OR ([ReportedAt] IS NOT NULL AND [ReportedByUserId] IS NOT NULL AND [ReportReasonCodeId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Messages_Conversations_ConversationId",
                        column: x => x.ConversationId,
                        principalSchema: "com",
                        principalTable: "Conversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "fil",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_ReasonCodes_ReportReasonCodeId",
                        column: x => x.ReportReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_Users_ReportedByUserId",
                        column: x => x.ReportedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_Users_SenderUserId",
                        column: x => x.SenderUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConversationMembers",
                schema: "com",
                columns: table => new
                {
                    ConversationId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    MemberRole = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    LastReadMessageId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversationMembers", x => new { x.ConversationId, x.UserId });
                    table.CheckConstraint("CK_ConversationMembers_MemberRole", "[MemberRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member')");
                    table.ForeignKey(
                        name: "FK_ConversationMembers_Conversations_ConversationId",
                        column: x => x.ConversationId,
                        principalSchema: "com",
                        principalTable: "Conversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConversationMembers_Messages_LastReadMessageId",
                        column: x => x.LastReadMessageId,
                        principalSchema: "com",
                        principalTable: "Messages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConversationMembers_Users_UserId",
                        column: x => x.UserId,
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
                    { 41, "off-platform-payment", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Asks to pay outside the app", null, "message-report", false, 1, null, null },
                    { 42, "abusive-or-rude", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Abusive or rude", null, "message-report", false, 2, null, null },
                    { 43, "harassment", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Harassment or threats", null, "message-report", false, 3, null, null },
                    { 44, "spam-or-scam", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Spam or scam", null, "message-report", false, 4, null, null },
                    { 45, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "message-report", true, 5, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMembers_LastReadMessageId",
                schema: "com",
                table: "ConversationMembers",
                column: "LastReadMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMembers_UserId",
                schema: "com",
                table: "ConversationMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_Conversations_BookingId",
                schema: "com",
                table: "Conversations",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ConversationId_Id",
                schema: "com",
                table: "Messages",
                columns: new[] { "ConversationId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ReportedByUserId",
                schema: "com",
                table: "Messages",
                column: "ReportedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ReportReasonCodeId",
                schema: "com",
                table: "Messages",
                column: "ReportReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "UX_Messages_FileId",
                schema: "com",
                table: "Messages",
                column: "FileId",
                unique: true,
                filter: "[FileId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Messages_PublicId",
                schema: "com",
                table: "Messages",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Messages_SenderUserId_ClientMessageId",
                schema: "com",
                table: "Messages",
                columns: new[] { "SenderUserId", "ClientMessageId" },
                unique: true);

            // Append-only table: a trigger rejects DELETE and changes to anything but the report columns.
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [com].[TR_Messages_AppendOnly] ON [com].[Messages] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''com.Messages is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([PublicId]) OR UPDATE([ConversationId]) OR UPDATE([SenderUserId]) OR UPDATE([Body]) OR UPDATE([FileId]) OR UPDATE([ClientMessageId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''com.Messages is append-only: only ReportedAt, ReportedByUserId, ReportReasonCodeId, ReportNote can change.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [com].[TR_Messages_AppendOnly];");

            migrationBuilder.DropTable(
                name: "ConversationMembers",
                schema: "com");

            migrationBuilder.DropTable(
                name: "Messages",
                schema: "com");

            migrationBuilder.DropTable(
                name: "Conversations",
                schema: "com");

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 41);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 42);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 43);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 44);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 45);
        }
    }
}
