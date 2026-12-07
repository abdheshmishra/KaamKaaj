using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomersAndReasonLists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "cus");

            migrationBuilder.AlterColumn<int>(
                name: "ReasonCodeId",
                schema: "ops",
                table: "AuditLogs",
                type: "int",
                nullable: true,
                oldClrType: typeof(short),
                oldType: "smallint",
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "Addresses",
                schema: "cus",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    WardId = table.Column<int>(type: "int", nullable: false),
                    StreetLandmark = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Addresses", x => x.Id);
                    table.CheckConstraint("CK_Addresses_Pin", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Addresses_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Addresses_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "geo",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerProfiles",
                schema: "cus",
                columns: table => new
                {
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    ProfilePhotoFileId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerProfiles", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_CustomerProfiles_Files_ProfilePhotoFileId",
                        column: x => x.ProfilePhotoFileId,
                        principalSchema: "fil",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerProfiles_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReasonCodes",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListCode = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Code = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    LabelEn = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    LabelNe = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    RequiresText = table.Column<bool>(type: "bit", nullable: false),
                    IsCustomerCaused = table.Column<bool>(type: "bit", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReasonCodes", x => x.Id);
                    table.CheckConstraint("CK_ReasonCodes_ListCode", "[ListCode] IN ('customer-cancel', 'provider-reject', 'provider-cancel', 'problem-report', 'contact-support', 'kyc-decision', 'restriction', 'review-hide', 'refund', 'admin-cancel', 'quote-reject', 'message-report', 'company-member-unavailable', 'support-escalation')");
                });

            migrationBuilder.InsertData(
                schema: "ops",
                table: "ReasonCodes",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedByUserId", "IsActive", "IsCustomerCaused", "LabelEn", "LabelNe", "ListCode", "RequiresText", "SortOrder", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 1, "changed-my-mind", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Changed my mind", null, "customer-cancel", false, 1, null, null },
                    { 2, "found-someone-else", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Found someone else", null, "customer-cancel", false, 2, null, null },
                    { 3, "booked-by-mistake", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Booked by mistake", null, "customer-cancel", false, 3, null, null },
                    { 4, "wrong-time-or-date", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Wrong time/date", null, "customer-cancel", false, 4, null, null },
                    { 5, "provider-asked-to-cancel", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Provider asked me to cancel", null, "customer-cancel", false, 5, null, null },
                    { 6, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "customer-cancel", true, 6, null, null },
                    { 7, "not-available", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Not available at that time", null, "provider-reject", false, 1, null, null },
                    { 8, "outside-service-area", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Outside my service area", null, "provider-reject", false, 2, null, null },
                    { 9, "not-in-my-skills", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Job not in my skills", null, "provider-reject", false, 3, null, null },
                    { 10, "price-not-suitable", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Price not suitable", null, "provider-reject", false, 4, null, null },
                    { 11, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "provider-reject", true, 5, null, null },
                    { 12, "emergency-or-illness", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Emergency/illness", null, "provider-cancel", false, 1, null, null },
                    { 13, "transport-problem", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Transport problem", null, "provider-cancel", false, 2, null, null },
                    { 14, "customer-unreachable", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Customer unreachable", null, "provider-cancel", false, 3, null, null },
                    { 15, "unsafe-location", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Unsafe location", null, "provider-cancel", false, 4, null, null },
                    { 16, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "provider-cancel", true, 5, null, null },
                    { 17, "work-not-completed", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Work not completed", null, "problem-report", false, 1, null, null },
                    { 18, "poor-quality", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Poor quality", null, "problem-report", false, 2, null, null },
                    { 19, "charged-more-than-agreed", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Charged more than agreed", null, "problem-report", false, 3, null, null },
                    { 20, "no-show", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "No-show", null, "problem-report", false, 4, null, null },
                    { 21, "damage-to-property", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Damage to property", null, "problem-report", false, 5, null, null },
                    { 22, "rude-or-unsafe", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Rude or unsafe behaviour", null, "problem-report", false, 6, null, null },
                    { 23, "payment-issue", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Payment issue", null, "problem-report", false, 7, null, null },
                    { 24, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "problem-report", true, 8, null, null },
                    { 25, "account-or-login", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Account or login", null, "contact-support", false, 1, null, null },
                    { 26, "verification", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Verification", null, "contact-support", false, 2, null, null },
                    { 27, "payments-or-payouts", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Payments/payouts", null, "contact-support", false, 3, null, null },
                    { 28, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "contact-support", true, 4, null, null },
                    { 29, "document-unclear", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Document unclear", null, "kyc-decision", false, 1, null, null },
                    { 30, "document-expired", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Document expired", null, "kyc-decision", false, 2, null, null },
                    { 31, "details-do-not-match", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Name/details don't match", null, "kyc-decision", false, 3, null, null },
                    { 32, "selfie-does-not-match", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Selfie doesn't match ID", null, "kyc-decision", false, 4, null, null },
                    { 33, "under-18", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Under 18", null, "kyc-decision", false, 5, null, null },
                    { 34, "duplicate-account", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Duplicate account", null, "kyc-decision", false, 6, null, null },
                    { 35, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "kyc-decision", true, 7, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderApplications_DecisionReasonCodeId",
                schema: "prv",
                table: "ProviderApplications",
                column: "DecisionReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_ReasonCodeId",
                schema: "ops",
                table: "AuditLogs",
                column: "ReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_UserId_IsDeleted",
                schema: "cus",
                table: "Addresses",
                columns: new[] { "UserId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_WardId",
                schema: "cus",
                table: "Addresses",
                column: "WardId");

            migrationBuilder.CreateIndex(
                name: "UX_Addresses_PublicId",
                schema: "cus",
                table: "Addresses",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Addresses_UserId_Default",
                schema: "cus",
                table: "Addresses",
                column: "UserId",
                unique: true,
                filter: "[IsDefault] = 1 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerProfiles_ProfilePhotoFileId",
                schema: "cus",
                table: "CustomerProfiles",
                column: "ProfilePhotoFileId");

            migrationBuilder.CreateIndex(
                name: "UX_ReasonCodes_ListCode_Code",
                schema: "ops",
                table: "ReasonCodes",
                columns: new[] { "ListCode", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_ReasonCodes_ReasonCodeId",
                schema: "ops",
                table: "AuditLogs",
                column: "ReasonCodeId",
                principalSchema: "ops",
                principalTable: "ReasonCodes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProviderApplications_ReasonCodes_DecisionReasonCodeId",
                schema: "prv",
                table: "ProviderApplications",
                column: "DecisionReasonCodeId",
                principalSchema: "ops",
                principalTable: "ReasonCodes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Customers who signed up before this table existed get their (empty) customer profile.
            migrationBuilder.Sql("""
                INSERT INTO [cus].[CustomerProfiles] ([UserId])
                SELECT u.[Id]
                FROM [idn].[Users] u
                WHERE EXISTS (SELECT 1 FROM [idn].[UserRoles] r WHERE r.[UserId] = u.[Id] AND r.[RoleId] = 1)
                  AND NOT EXISTS (SELECT 1 FROM [cus].[CustomerProfiles] p WHERE p.[UserId] = u.[Id]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AuditLogs_ReasonCodes_ReasonCodeId",
                schema: "ops",
                table: "AuditLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ProviderApplications_ReasonCodes_DecisionReasonCodeId",
                schema: "prv",
                table: "ProviderApplications");

            migrationBuilder.DropTable(
                name: "Addresses",
                schema: "cus");

            migrationBuilder.DropTable(
                name: "CustomerProfiles",
                schema: "cus");

            migrationBuilder.DropTable(
                name: "ReasonCodes",
                schema: "ops");

            migrationBuilder.DropIndex(
                name: "IX_ProviderApplications_DecisionReasonCodeId",
                schema: "prv",
                table: "ProviderApplications");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_ReasonCodeId",
                schema: "ops",
                table: "AuditLogs");

            migrationBuilder.AlterColumn<short>(
                name: "ReasonCodeId",
                schema: "ops",
                table: "AuditLogs",
                type: "smallint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
