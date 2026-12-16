using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Reviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Reviews",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    ReviewerUserId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    MemberUserId = table.Column<long>(type: "bigint", nullable: true),
                    Rating = table.Column<byte>(type: "tinyint", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    HiddenAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    HiddenByUserId = table.Column<long>(type: "bigint", nullable: true),
                    HiddenReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.CheckConstraint("CK_Reviews_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Reviews_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_ReasonCodes_HiddenReasonCodeId",
                        column: x => x.HiddenReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_Users_HiddenByUserId",
                        column: x => x.HiddenByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_Users_MemberUserId",
                        column: x => x.MemberUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_Users_ReviewerUserId",
                        column: x => x.ReviewerUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewReplies",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReviewId = table.Column<long>(type: "bigint", nullable: false),
                    AuthorUserId = table.Column<long>(type: "bigint", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    HiddenAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    HiddenByUserId = table.Column<long>(type: "bigint", nullable: true),
                    HiddenReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewReplies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewReplies_ReasonCodes_HiddenReasonCodeId",
                        column: x => x.HiddenReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewReplies_Reviews_ReviewId",
                        column: x => x.ReviewId,
                        principalSchema: "trs",
                        principalTable: "Reviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewReplies_Users_AuthorUserId",
                        column: x => x.AuthorUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewReplies_Users_HiddenByUserId",
                        column: x => x.HiddenByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReplies_AuthorUserId",
                schema: "trs",
                table: "ReviewReplies",
                column: "AuthorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReplies_HiddenByUserId",
                schema: "trs",
                table: "ReviewReplies",
                column: "HiddenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReplies_HiddenReasonCodeId",
                schema: "trs",
                table: "ReviewReplies",
                column: "HiddenReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "UX_ReviewReplies_ReviewId",
                schema: "trs",
                table: "ReviewReplies",
                column: "ReviewId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_HiddenByUserId",
                schema: "trs",
                table: "Reviews",
                column: "HiddenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_HiddenReasonCodeId",
                schema: "trs",
                table: "Reviews",
                column: "HiddenReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_MemberUserId",
                schema: "trs",
                table: "Reviews",
                column: "MemberUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_ProviderId_HiddenAt_CreatedAt",
                schema: "trs",
                table: "Reviews",
                columns: new[] { "ProviderId", "HiddenAt", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_ReviewerUserId_CreatedAt",
                schema: "trs",
                table: "Reviews",
                columns: new[] { "ReviewerUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_Reviews_BookingId_ReviewerUserId",
                schema: "trs",
                table: "Reviews",
                columns: new[] { "BookingId", "ReviewerUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Reviews_PublicId",
                schema: "trs",
                table: "Reviews",
                column: "PublicId",
                unique: true);

            // Append-only tables: a trigger rejects DELETE and changes to protected columns.
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [trs].[TR_Reviews_AppendOnly] ON [trs].[Reviews] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''trs.Reviews is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([PublicId]) OR UPDATE([BookingId]) OR UPDATE([ReviewerUserId]) OR UPDATE([ProviderId]) OR UPDATE([MemberUserId]) OR UPDATE([Rating]) OR UPDATE([Comment]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''trs.Reviews is append-only: only HiddenAt, HiddenByUserId, HiddenReasonCodeId can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [trs].[TR_ReviewReplies_AppendOnly] ON [trs].[ReviewReplies] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''trs.ReviewReplies is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([ReviewId]) OR UPDATE([AuthorUserId]) OR UPDATE([Body]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''trs.ReviewReplies is append-only: only HiddenAt, HiddenByUserId, HiddenReasonCodeId can change.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [trs].[TR_Reviews_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [trs].[TR_ReviewReplies_AppendOnly];");

            migrationBuilder.DropTable(
                name: "ReviewReplies",
                schema: "trs");

            migrationBuilder.DropTable(
                name: "Reviews",
                schema: "trs");
        }
    }
}
