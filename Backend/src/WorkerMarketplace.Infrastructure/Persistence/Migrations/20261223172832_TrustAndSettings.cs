using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrustAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountRestrictions",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    Level = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ReasonCodeId = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    StartsAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LiftedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LiftedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountRestrictions", x => x.Id);
                    table.CheckConstraint("CK_AccountRestrictions_Level", "[Level] IN ('Restricted', 'Suspended')");
                    table.CheckConstraint("CK_AccountRestrictions_Lifted", "([LiftedAt] IS NULL AND [LiftedByUserId] IS NULL) OR [LiftedAt] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_AccountRestrictions_ReasonCodes_ReasonCodeId",
                        column: x => x.ReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountRestrictions_Users_LiftedByUserId",
                        column: x => x.LiftedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountRestrictions_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CaseRecommendations",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CaseId = table.Column<long>(type: "bigint", nullable: false),
                    AgentUserId = table.Column<long>(type: "bigint", nullable: false),
                    RecommendedOutcomesJson = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseRecommendations", x => x.Id);
                    table.CheckConstraint("CK_CaseRecommendations_RecommendedOutcomesJson", "ISJSON([RecommendedOutcomesJson]) = 1");
                    table.ForeignKey(
                        name: "FK_CaseRecommendations_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "trs",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseRecommendations_Users_AgentUserId",
                        column: x => x.AgentUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DisputeResolutions",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CaseId = table.Column<long>(type: "bigint", nullable: false),
                    ResolvedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReasonNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    FinalBookingStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    FollowUpBookingId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DisputeResolutions", x => x.Id);
                    table.CheckConstraint("CK_DisputeResolutions_FinalBookingStatus", "[FinalBookingStatus] IN ('Completed', 'Refunded', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_DisputeResolutions_Bookings_FollowUpBookingId",
                        column: x => x.FollowUpBookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DisputeResolutions_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "trs",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DisputeResolutions_Users_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FraudFlags",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectUserId = table.Column<long>(type: "bigint", nullable: true),
                    ProviderId = table.Column<long>(type: "bigint", nullable: true),
                    BookingId = table.Column<long>(type: "bigint", nullable: true),
                    FlagType = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Source = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Severity = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResolvedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FraudFlags", x => x.Id);
                    table.CheckConstraint("CK_FraudFlags_Severity", "[Severity] IN ('Low', 'Medium', 'High')");
                    table.CheckConstraint("CK_FraudFlags_Source", "[Source] IN ('Rule', 'Admin')");
                    table.CheckConstraint("CK_FraudFlags_Status", "[Status] IN ('Open', 'Dismissed', 'Actioned')");
                    table.CheckConstraint("CK_FraudFlags_Subject", "[SubjectUserId] IS NOT NULL OR [ProviderId] IS NOT NULL OR [BookingId] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_FraudFlags_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FraudFlags_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FraudFlags_Users_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FraudFlags_Users_SubjectUserId",
                        column: x => x.SubjectUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductEvents",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventType = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: true),
                    AnonymousId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SessionPublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    PropsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductEvents", x => x.Id);
                    table.CheckConstraint("CK_ProductEvents_EventType", "[EventType] IN ('search', 'provider-viewed', 'booking-started', 'booking-submitted', 'quote-request-started', 'quote-request-submitted')");
                    table.CheckConstraint("CK_ProductEvents_PropsJson", "[PropsJson] IS NULL OR ISJSON([PropsJson]) = 1");
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                schema: "ops",
                columns: table => new
                {
                    Key = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    ValueType = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ValidFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                        .Annotation("SqlServer:TemporalIsPeriodStartColumn", true),
                    ValidToUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                        .Annotation("SqlServer:TemporalIsPeriodEndColumn", true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Key);
                    table.CheckConstraint("CK_SystemSettings_ValueType", "[ValueType] IN ('int', 'decimal', 'bool', 'string')");
                })
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "SystemSettingsHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "ops")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.CreateTable(
                name: "DisputeOutcomes",
                schema: "trs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ResolutionId = table.Column<long>(type: "bigint", nullable: false),
                    Outcome = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    FaultParty = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RefundId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DisputeOutcomes", x => x.Id);
                    table.CheckConstraint("CK_DisputeOutcomes_Amount", "[Amount] IS NULL OR [Amount] > 0");
                    table.CheckConstraint("CK_DisputeOutcomes_FaultParty", "[FaultParty] IS NULL OR [FaultParty] IN ('Provider', 'Platform')");
                    table.CheckConstraint("CK_DisputeOutcomes_Outcome", "[Outcome] IN ('NoAction', 'PriceReduction', 'PartialRefund', 'FullRefund', 'Rework', 'ProviderPenalty', 'CustomerPenalty')");
                    table.ForeignKey(
                        name: "FK_DisputeOutcomes_DisputeResolutions_ResolutionId",
                        column: x => x.ResolutionId,
                        principalSchema: "trs",
                        principalTable: "DisputeResolutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DisputeOutcomes_Refunds_RefundId",
                        column: x => x.RefundId,
                        principalSchema: "pay",
                        principalTable: "Refunds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ops",
                table: "ReasonCodes",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedByUserId", "IsActive", "IsCustomerCaused", "LabelEn", "LabelNe", "ListCode", "RequiresText", "SortOrder", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 46, "cash-mismatch-pattern", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Repeated cash mismatches", null, "restriction", false, 1, null, null },
                    { 47, "safety-concern", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Safety concern", null, "restriction", false, 2, null, null },
                    { 48, "policy-breach", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Breach of platform rules", null, "restriction", false, 3, null, null },
                    { 49, "fraud-suspected", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Suspected fraud", null, "restriction", false, 4, null, null },
                    { 50, "abusive-behaviour", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Abusive behaviour", null, "restriction", false, 5, null, null },
                    { 51, "repeated-no-shows", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Repeated no-shows", null, "restriction", false, 6, null, null },
                    { 52, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "restriction", true, 7, null, null },
                    { 53, "customer-not-reachable", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Customer not reachable", null, "admin-cancel", false, 1, null, null },
                    { 54, "provider-not-reachable", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Provider not reachable", null, "admin-cancel", false, 2, null, null },
                    { 55, "provider-suspended-safety", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Provider suspended for safety", null, "admin-cancel", false, 3, null, null },
                    { 56, "customer-suspended-safety", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Customer suspended for safety", null, "admin-cancel", false, 4, null, null },
                    { 57, "duplicate-booking", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Duplicate booking", null, "admin-cancel", false, 5, null, null },
                    { 58, "asked-by-customer", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Customer asked support to cancel", null, "admin-cancel", false, 6, null, null },
                    { 59, "asked-by-provider", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Provider asked support to cancel", null, "admin-cancel", false, 7, null, null },
                    { 60, "other", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "Other", null, "admin-cancel", true, 8, null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountRestrictions_LiftedByUserId",
                schema: "trs",
                table: "AccountRestrictions",
                column: "LiftedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountRestrictions_ReasonCodeId",
                schema: "trs",
                table: "AccountRestrictions",
                column: "ReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountRestrictions_UserId_StartsAt",
                schema: "trs",
                table: "AccountRestrictions",
                columns: new[] { "UserId", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "UX_AccountRestrictions_PublicId",
                schema: "trs",
                table: "AccountRestrictions",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AccountRestrictions_UserId_Current",
                schema: "trs",
                table: "AccountRestrictions",
                column: "UserId",
                unique: true,
                filter: "[LiftedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CaseRecommendations_AgentUserId",
                schema: "trs",
                table: "CaseRecommendations",
                column: "AgentUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseRecommendations_CaseId",
                schema: "trs",
                table: "CaseRecommendations",
                column: "CaseId");

            migrationBuilder.CreateIndex(
                name: "IX_DisputeOutcomes_RefundId",
                schema: "trs",
                table: "DisputeOutcomes",
                column: "RefundId");

            migrationBuilder.CreateIndex(
                name: "UX_DisputeOutcomes_ResolutionId_Outcome",
                schema: "trs",
                table: "DisputeOutcomes",
                columns: new[] { "ResolutionId", "Outcome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DisputeResolutions_FollowUpBookingId",
                schema: "trs",
                table: "DisputeResolutions",
                column: "FollowUpBookingId");

            migrationBuilder.CreateIndex(
                name: "IX_DisputeResolutions_ResolvedByUserId",
                schema: "trs",
                table: "DisputeResolutions",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_DisputeResolutions_CaseId",
                schema: "trs",
                table: "DisputeResolutions",
                column: "CaseId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FraudFlags_BookingId",
                schema: "trs",
                table: "FraudFlags",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_FraudFlags_ProviderId",
                schema: "trs",
                table: "FraudFlags",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_FraudFlags_ResolvedByUserId",
                schema: "trs",
                table: "FraudFlags",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FraudFlags_Status_CreatedAt",
                schema: "trs",
                table: "FraudFlags",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FraudFlags_SubjectUserId",
                schema: "trs",
                table: "FraudFlags",
                column: "SubjectUserId");

            migrationBuilder.CreateIndex(
                name: "UX_FraudFlags_PublicId",
                schema: "trs",
                table: "FraudFlags",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductEvents_EventType_OccurredAt",
                schema: "ops",
                table: "ProductEvents",
                columns: new[] { "EventType", "OccurredAt" });

            // Append-only tables: a trigger rejects DELETE and changes to protected columns.
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [trs].[TR_CaseRecommendations_AppendOnly] ON [trs].[CaseRecommendations] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''trs.CaseRecommendations is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([CaseId]) OR UPDATE([AgentUserId]) OR UPDATE([RecommendedOutcomesJson]) OR UPDATE([Note]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''trs.CaseRecommendations is append-only: rows cannot be changed.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [ops].[TR_ProductEvents_AppendOnly] ON [ops].[ProductEvents] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''ops.ProductEvents is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([EventType]) OR UPDATE([UserId]) OR UPDATE([AnonymousId]) OR UPDATE([SessionPublicId]) OR UPDATE([OccurredAt]) OR UPDATE([PropsJson]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''ops.ProductEvents is append-only: rows cannot be changed.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [trs].[TR_CaseRecommendations_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [ops].[TR_ProductEvents_AppendOnly];");

            migrationBuilder.DropTable(
                name: "AccountRestrictions",
                schema: "trs");

            migrationBuilder.DropTable(
                name: "CaseRecommendations",
                schema: "trs");

            migrationBuilder.DropTable(
                name: "DisputeOutcomes",
                schema: "trs");

            migrationBuilder.DropTable(
                name: "FraudFlags",
                schema: "trs");

            migrationBuilder.DropTable(
                name: "ProductEvents",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "SystemSettings",
                schema: "ops")
                .Annotation("SqlServer:IsTemporal", true)
                .Annotation("SqlServer:TemporalHistoryTableName", "SystemSettingsHistory")
                .Annotation("SqlServer:TemporalHistoryTableSchema", "ops")
                .Annotation("SqlServer:TemporalPeriodEndColumnName", "ValidToUtc")
                .Annotation("SqlServer:TemporalPeriodStartColumnName", "ValidFromUtc");

            migrationBuilder.DropTable(
                name: "DisputeResolutions",
                schema: "trs");

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 46);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 47);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 48);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 49);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 50);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 51);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 52);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 53);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 54);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 55);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 56);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 57);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 58);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 59);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 60);
        }
    }
}
