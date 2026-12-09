using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuoteRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "JobRequests",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerUserId = table.Column<long>(type: "bigint", nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    AddressId = table.Column<long>(type: "bigint", nullable: false),
                    WardId = table.Column<int>(type: "int", nullable: false),
                    PreferredFrom = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    PreferredTo = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    PreferredTimeOfDay = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    BudgetMin = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    BudgetMax = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    BookedBookingId = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRequests", x => x.Id);
                    table.CheckConstraint("CK_JobRequests_Budget", "[BudgetMin] IS NULL OR [BudgetMax] IS NULL OR [BudgetMin] <= [BudgetMax]");
                    table.CheckConstraint("CK_JobRequests_PreferredTimeOfDay", "[PreferredTimeOfDay] IN ('Any', 'Morning', 'Afternoon', 'Evening')");
                    table.CheckConstraint("CK_JobRequests_Status", "[Status] IN ('Open', 'QuotesReceived', 'Booked', 'Expired', 'Cancelled')");
                    table.CheckConstraint("CK_JobRequests_Window", "[PreferredFrom] IS NULL OR [PreferredTo] IS NULL OR [PreferredFrom] <= [PreferredTo]");
                    table.ForeignKey(
                        name: "FK_JobRequests_Addresses_AddressId",
                        column: x => x.AddressId,
                        principalSchema: "cus",
                        principalTable: "Addresses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRequests_Bookings_BookedBookingId",
                        column: x => x.BookedBookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRequests_ServiceCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "cat",
                        principalTable: "ServiceCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRequests_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "cat",
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRequests_Users_CustomerUserId",
                        column: x => x.CustomerUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRequests_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "geo",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InspectionOffers",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRequestId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    Fee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TermsText = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ValidUntil = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ProposedSlotStart = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ProposedSlotEnd = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionOffers", x => x.Id);
                    table.CheckConstraint("CK_InspectionOffers_Fee", "[Fee] >= 0");
                    table.CheckConstraint("CK_InspectionOffers_Slot", "[ProposedSlotStart] < [ProposedSlotEnd]");
                    table.CheckConstraint("CK_InspectionOffers_Status", "[Status] IN ('Offered', 'Selected', 'NotSelected', 'Withdrawn', 'Expired')");
                    table.ForeignKey(
                        name: "FK_InspectionOffers_JobRequests_JobRequestId",
                        column: x => x.JobRequestId,
                        principalSchema: "bkg",
                        principalTable: "JobRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionOffers_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobRequestRecipients",
                schema: "bkg",
                columns: table => new
                {
                    JobRequestId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    NotifiedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Response = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    DeclineReasonCodeId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRequestRecipients", x => new { x.JobRequestId, x.ProviderId });
                    table.CheckConstraint("CK_JobRequestRecipients_Response", "[Response] IN ('Pending', 'Quoted', 'InspectionOffered', 'Declined')");
                    table.ForeignKey(
                        name: "FK_JobRequestRecipients_JobRequests_JobRequestId",
                        column: x => x.JobRequestId,
                        principalSchema: "bkg",
                        principalTable: "JobRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRequestRecipients_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRequestRecipients_ReasonCodes_DeclineReasonCodeId",
                        column: x => x.DeclineReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Quotes",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRequestId = table.Column<long>(type: "bigint", nullable: true),
                    BookingId = table.Column<long>(type: "bigint", nullable: true),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    Purpose = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CurrentVersionNo = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quotes", x => x.Id);
                    table.CheckConstraint("CK_Quotes_Owner", "[JobRequestId] IS NOT NULL OR [BookingId] IS NOT NULL");
                    table.CheckConstraint("CK_Quotes_Purpose", "[Purpose] IN ('Initial', 'AfterInspection', 'ExtraWork', 'OnSite')");
                    table.ForeignKey(
                        name: "FK_Quotes_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quotes_JobRequests_JobRequestId",
                        column: x => x.JobRequestId,
                        principalSchema: "bkg",
                        principalTable: "JobRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quotes_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuoteVersions",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QuoteId = table.Column<long>(type: "bigint", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Discount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EstimatedDuration = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TermsText = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ProposedSlotStart = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ProposedSlotEnd = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ValidUntil = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    SubmittedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DecidedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DecisionChannel = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuoteVersions", x => x.Id);
                    table.CheckConstraint("CK_QuoteVersions_DecisionChannel", "[DecisionChannel] IS NULL OR [DecisionChannel] IN ('App', 'Web')");
                    table.CheckConstraint("CK_QuoteVersions_Slot", "[ProposedSlotStart] IS NULL OR [ProposedSlotEnd] IS NULL OR [ProposedSlotStart] < [ProposedSlotEnd]");
                    table.CheckConstraint("CK_QuoteVersions_Status", "[Status] IN ('Submitted', 'Selected', 'NotSelected', 'Approved', 'Rejected', 'Expired', 'Superseded', 'Withdrawn')");
                    table.CheckConstraint("CK_QuoteVersions_Totals", "[Total] = [Subtotal] - [Discount] AND [Discount] >= 0 AND [Total] >= 0");
                    table.ForeignKey(
                        name: "FK_QuoteVersions_Quotes_QuoteId",
                        column: x => x.QuoteId,
                        principalSchema: "bkg",
                        principalTable: "Quotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuoteVersions_Users_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuoteVersions_Users_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuoteItems",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QuoteVersionId = table.Column<long>(type: "bigint", nullable: false),
                    LineNo = table.Column<short>(type: "smallint", nullable: false),
                    ItemType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, computedColumnSql: "CAST(ROUND([Quantity] * [UnitPrice], 2) AS decimal(18,2))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuoteItems", x => x.Id);
                    table.CheckConstraint("CK_QuoteItems_ItemType", "[ItemType] IN ('Labour', 'Materials', 'Travel', 'Other')");
                    table.CheckConstraint("CK_QuoteItems_Quantity", "[Quantity] > 0");
                    table.CheckConstraint("CK_QuoteItems_UnitPrice", "[UnitPrice] >= 0");
                    table.ForeignKey(
                        name: "FK_QuoteItems_QuoteVersions_QuoteVersionId",
                        column: x => x.QuoteVersionId,
                        principalSchema: "bkg",
                        principalTable: "QuoteVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ApprovedQuoteVersionId",
                schema: "bkg",
                table: "Bookings",
                column: "ApprovedQuoteVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_InspectionOfferId",
                schema: "bkg",
                table: "Bookings",
                column: "InspectionOfferId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_JobRequestId",
                schema: "bkg",
                table: "Bookings",
                column: "JobRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFiles_JobRequestId",
                schema: "bkg",
                table: "BookingFiles",
                column: "JobRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionOffers_ProviderId",
                schema: "bkg",
                table: "InspectionOffers",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "UX_InspectionOffers_JobRequestId_ProviderId_Offered",
                schema: "bkg",
                table: "InspectionOffers",
                columns: new[] { "JobRequestId", "ProviderId" },
                unique: true,
                filter: "[Status] = 'Offered'");

            migrationBuilder.CreateIndex(
                name: "UX_InspectionOffers_PublicId",
                schema: "bkg",
                table: "InspectionOffers",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobRequestRecipients_DeclineReasonCodeId",
                schema: "bkg",
                table: "JobRequestRecipients",
                column: "DeclineReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRequestRecipients_ProviderId_Response",
                schema: "bkg",
                table: "JobRequestRecipients",
                columns: new[] { "ProviderId", "Response" });

            migrationBuilder.CreateIndex(
                name: "IX_JobRequests_AddressId",
                schema: "bkg",
                table: "JobRequests",
                column: "AddressId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRequests_BookedBookingId",
                schema: "bkg",
                table: "JobRequests",
                column: "BookedBookingId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRequests_CategoryId",
                schema: "bkg",
                table: "JobRequests",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRequests_CustomerUserId_CreatedAt",
                schema: "bkg",
                table: "JobRequests",
                columns: new[] { "CustomerUserId", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_JobRequests_ServiceId",
                schema: "bkg",
                table: "JobRequests",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRequests_Status_ExpiresAt",
                schema: "bkg",
                table: "JobRequests",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobRequests_WardId",
                schema: "bkg",
                table: "JobRequests",
                column: "WardId");

            migrationBuilder.CreateIndex(
                name: "UX_JobRequests_PublicId",
                schema: "bkg",
                table: "JobRequests",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_QuoteItems_QuoteVersionId_LineNo",
                schema: "bkg",
                table: "QuoteItems",
                columns: new[] { "QuoteVersionId", "LineNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quotes_BookingId",
                schema: "bkg",
                table: "Quotes",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotes_ProviderId",
                schema: "bkg",
                table: "Quotes",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "UX_Quotes_JobRequestId_ProviderId",
                schema: "bkg",
                table: "Quotes",
                columns: new[] { "JobRequestId", "ProviderId" },
                unique: true,
                filter: "[JobRequestId] IS NOT NULL AND [BookingId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Quotes_PublicId",
                schema: "bkg",
                table: "Quotes",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuoteVersions_DecidedByUserId",
                schema: "bkg",
                table: "QuoteVersions",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_QuoteVersions_Status_ValidUntil",
                schema: "bkg",
                table: "QuoteVersions",
                columns: new[] { "Status", "ValidUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_QuoteVersions_SubmittedByUserId",
                schema: "bkg",
                table: "QuoteVersions",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_QuoteVersions_QuoteId_VersionNo",
                schema: "bkg",
                table: "QuoteVersions",
                columns: new[] { "QuoteId", "VersionNo" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingFiles_JobRequests_JobRequestId",
                schema: "bkg",
                table: "BookingFiles",
                column: "JobRequestId",
                principalSchema: "bkg",
                principalTable: "JobRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_InspectionOffers_InspectionOfferId",
                schema: "bkg",
                table: "Bookings",
                column: "InspectionOfferId",
                principalSchema: "bkg",
                principalTable: "InspectionOffers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_JobRequests_JobRequestId",
                schema: "bkg",
                table: "Bookings",
                column: "JobRequestId",
                principalSchema: "bkg",
                principalTable: "JobRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_QuoteVersions_ApprovedQuoteVersionId",
                schema: "bkg",
                table: "Bookings",
                column: "ApprovedQuoteVersionId",
                principalSchema: "bkg",
                principalTable: "QuoteVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Append-only tables: a trigger rejects DELETE and changes to protected columns.
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [bkg].[TR_QuoteVersions_AppendOnly] ON [bkg].[QuoteVersions] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''bkg.QuoteVersions is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([QuoteId]) OR UPDATE([VersionNo]) OR UPDATE([Subtotal]) OR UPDATE([Discount]) OR UPDATE([Total]) OR UPDATE([EstimatedDuration]) OR UPDATE([TermsText]) OR UPDATE([ProposedSlotStart]) OR UPDATE([ProposedSlotEnd]) OR UPDATE([ValidUntil]) OR UPDATE([SubmittedByUserId]) OR UPDATE([SubmittedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''bkg.QuoteVersions is append-only: only Status, DecidedByUserId, DecidedAt, DecisionChannel can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [bkg].[TR_QuoteItems_AppendOnly] ON [bkg].[QuoteItems] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''bkg.QuoteItems is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([QuoteVersionId]) OR UPDATE([LineNo]) OR UPDATE([ItemType]) OR UPDATE([Description]) OR UPDATE([Quantity]) OR UPDATE([Unit]) OR UPDATE([UnitPrice])
        THROW 51001, ''bkg.QuoteItems is append-only: rows cannot be changed.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [bkg].[TR_QuoteVersions_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [bkg].[TR_QuoteItems_AppendOnly];");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingFiles_JobRequests_JobRequestId",
                schema: "bkg",
                table: "BookingFiles");

            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_InspectionOffers_InspectionOfferId",
                schema: "bkg",
                table: "Bookings");

            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_JobRequests_JobRequestId",
                schema: "bkg",
                table: "Bookings");

            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_QuoteVersions_ApprovedQuoteVersionId",
                schema: "bkg",
                table: "Bookings");

            migrationBuilder.DropTable(
                name: "InspectionOffers",
                schema: "bkg");

            migrationBuilder.DropTable(
                name: "JobRequestRecipients",
                schema: "bkg");

            migrationBuilder.DropTable(
                name: "QuoteItems",
                schema: "bkg");

            migrationBuilder.DropTable(
                name: "QuoteVersions",
                schema: "bkg");

            migrationBuilder.DropTable(
                name: "Quotes",
                schema: "bkg");

            migrationBuilder.DropTable(
                name: "JobRequests",
                schema: "bkg");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_ApprovedQuoteVersionId",
                schema: "bkg",
                table: "Bookings");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_InspectionOfferId",
                schema: "bkg",
                table: "Bookings");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_JobRequestId",
                schema: "bkg",
                table: "Bookings");

            migrationBuilder.DropIndex(
                name: "IX_BookingFiles_JobRequestId",
                schema: "bkg",
                table: "BookingFiles");
        }
    }
}
