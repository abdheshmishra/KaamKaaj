using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingsAndOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ReasonCodes_ListCode",
                schema: "ops",
                table: "ReasonCodes");

            migrationBuilder.EnsureSchema(
                name: "bkg");

            migrationBuilder.EnsureSchema(
                name: "com");

            migrationBuilder.CreateSequence(
                name: "BookingNumberSeq",
                schema: "bkg",
                startValue: 10001L);

            migrationBuilder.CreateTable(
                name: "Bookings",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    BookingType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CustomerUserId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    JobRequestId = table.Column<long>(type: "bigint", nullable: true),
                    InspectionOfferId = table.Column<long>(type: "bigint", nullable: true),
                    ParentBookingId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    AddressId = table.Column<long>(type: "bigint", nullable: false),
                    WardId = table.Column<int>(type: "int", nullable: false),
                    AddressText = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    SlotStart = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    SlotEnd = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    EstimatedTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    VisitFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    InspectionFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CommissionPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ApprovedQuoteVersionId = table.Column<long>(type: "bigint", nullable: true),
                    FinalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PaymentMethod = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ResponseDueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    AssignDueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    EnRouteAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ArrivedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    WorkStartedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    WorkSubmittedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CompletionMethod = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CancelledByUserId = table.Column<long>(type: "bigint", nullable: true),
                    CancelledByRole = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    CancelReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    CancelNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CancellationFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CancelPolicyCode = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    CancelCustomerCaused = table.Column<bool>(type: "bit", nullable: true),
                    HasOpenDispute = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bookings", x => x.Id);
                    table.CheckConstraint("CK_Bookings_BookingType", "[BookingType] IN ('FixedPrice', 'Quotation', 'Inspection')");
                    table.CheckConstraint("CK_Bookings_Cancelled", "[Status] <> 'Cancelled' OR ([CancelledAt] IS NOT NULL AND [CancelledByRole] IS NOT NULL AND [CancelReasonCodeId] IS NOT NULL)");
                    table.CheckConstraint("CK_Bookings_CancelledByRole", "[CancelledByRole] IS NULL OR [CancelledByRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member', 'Support', 'Admin', 'System')");
                    table.CheckConstraint("CK_Bookings_CompletionMethod", "[CompletionMethod] IS NULL OR [CompletionMethod] IN ('CustomerApp', 'CustomerCodeViaProvider', 'AdminManual')");
                    table.CheckConstraint("CK_Bookings_PaymentMethod", "[PaymentMethod] IN ('Cash', 'Online')");
                    table.CheckConstraint("CK_Bookings_Pin", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL)");
                    table.CheckConstraint("CK_Bookings_Slot", "[SlotStart] < [SlotEnd]");
                    table.CheckConstraint("CK_Bookings_Status", "[Status] IN ('Requested', 'Assigned', 'Accepted', 'WorkerEnRoute', 'Arrived', 'Inspection', 'QuotationPending', 'QuotationApproved', 'InProgress', 'WorkSubmitted', 'Completed', 'Disputed', 'Cancelled', 'Refunded')");
                    table.ForeignKey(
                        name: "FK_Bookings_Addresses_AddressId",
                        column: x => x.AddressId,
                        principalSchema: "cus",
                        principalTable: "Addresses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Bookings_ParentBookingId",
                        column: x => x.ParentBookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_ReasonCodes_CancelReasonCodeId",
                        column: x => x.CancelReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "cat",
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Users_CancelledByUserId",
                        column: x => x.CancelledByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Users_CustomerUserId",
                        column: x => x.CustomerUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "geo",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "com",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageType = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Channel = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Attempts = table.Column<byte>(type: "tinyint", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                    table.CheckConstraint("CK_OutboxMessages_Channel", "[Channel] IS NULL OR [Channel] IN ('Push', 'Sms', 'SignalR', 'Email', 'Internal')");
                    table.CheckConstraint("CK_OutboxMessages_PayloadJson", "ISJSON([PayloadJson]) = 1");
                    table.CheckConstraint("CK_OutboxMessages_Status", "[Status] IN ('Pending', 'Processing', 'Sent', 'Failed', 'Dead')");
                });

            migrationBuilder.CreateTable(
                name: "BookingFiles",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<long>(type: "bigint", nullable: true),
                    JobRequestId = table.Column<long>(type: "bigint", nullable: true),
                    FileId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    UploadedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingFiles", x => x.Id);
                    table.CheckConstraint("CK_BookingFiles_Kind", "[Kind] IN ('CustomerIssuePhoto', 'WorkEvidence', 'ExtraWorkPhoto', 'InspectionPhoto')");
                    table.CheckConstraint("CK_BookingFiles_Owner", "([BookingId] IS NULL AND [JobRequestId] IS NOT NULL) OR ([BookingId] IS NOT NULL AND [JobRequestId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_BookingFiles_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFiles_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "fil",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingFiles_Users_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookingStatusHistory",
                schema: "bkg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    FromStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    ToStatus = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Action = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    ActorUserId = table.Column<long>(type: "bigint", nullable: true),
                    ActorRole = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CorrelationId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingStatusHistory", x => x.Id);
                    table.CheckConstraint("CK_BookingStatusHistory_ActorRole", "[ActorRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member', 'Support', 'Admin', 'System')");
                    table.CheckConstraint("CK_BookingStatusHistory_FromStatus", "[FromStatus] IS NULL OR [FromStatus] IN ('Requested', 'Assigned', 'Accepted', 'WorkerEnRoute', 'Arrived', 'Inspection', 'QuotationPending', 'QuotationApproved', 'InProgress', 'WorkSubmitted', 'Completed', 'Disputed', 'Cancelled', 'Refunded')");
                    table.CheckConstraint("CK_BookingStatusHistory_ToStatus", "[ToStatus] IN ('Requested', 'Assigned', 'Accepted', 'WorkerEnRoute', 'Arrived', 'Inspection', 'QuotationPending', 'QuotationApproved', 'InProgress', 'WorkSubmitted', 'Completed', 'Disputed', 'Cancelled', 'Refunded')");
                    table.ForeignKey(
                        name: "FK_BookingStatusHistory_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingStatusHistory_ReasonCodes_ReasonCodeId",
                        column: x => x.ReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingStatusHistory_Users_ActorUserId",
                        column: x => x.ActorUserId,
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
                    { 36, "provider-no-response", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "The provider did not answer in time", null, "system-cancel", false, 1, null, null },
                    { 37, "company-unassigned-at-slot-start", new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified), null, true, null, "No team member was assigned before the start time", null, "system-cancel", false, 2, null, null }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReasonCodes_ListCode",
                schema: "ops",
                table: "ReasonCodes",
                sql: "[ListCode] IN ('customer-cancel', 'provider-reject', 'provider-cancel', 'problem-report', 'contact-support', 'kyc-decision', 'restriction', 'review-hide', 'refund', 'admin-cancel', 'quote-reject', 'message-report', 'company-member-unavailable', 'support-escalation', 'system-cancel')");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFiles_BookingId",
                schema: "bkg",
                table: "BookingFiles",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingFiles_UploadedByUserId",
                schema: "bkg",
                table: "BookingFiles",
                column: "UploadedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_BookingFiles_FileId",
                schema: "bkg",
                table: "BookingFiles",
                column: "FileId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_AddressId",
                schema: "bkg",
                table: "Bookings",
                column: "AddressId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_CancelledByUserId",
                schema: "bkg",
                table: "Bookings",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_CancelReasonCodeId",
                schema: "bkg",
                table: "Bookings",
                column: "CancelReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_CustomerUserId_CreatedAt",
                schema: "bkg",
                table: "Bookings",
                columns: new[] { "CustomerUserId", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ParentBookingId",
                schema: "bkg",
                table: "Bookings",
                column: "ParentBookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ProviderId_Status_SlotStart",
                schema: "bkg",
                table: "Bookings",
                columns: new[] { "ProviderId", "Status", "SlotStart" });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ServiceId",
                schema: "bkg",
                table: "Bookings",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_Status_ResponseDueAt",
                schema: "bkg",
                table: "Bookings",
                columns: new[] { "Status", "ResponseDueAt" },
                filter: "[Status] = 'Requested'");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_Status_WorkSubmittedAt",
                schema: "bkg",
                table: "Bookings",
                columns: new[] { "Status", "WorkSubmittedAt" },
                filter: "[Status] = 'WorkSubmitted'");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_WardId",
                schema: "bkg",
                table: "Bookings",
                column: "WardId");

            migrationBuilder.CreateIndex(
                name: "UX_Bookings_BookingNumber",
                schema: "bkg",
                table: "Bookings",
                column: "BookingNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Bookings_PublicId",
                schema: "bkg",
                table: "Bookings",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookingStatusHistory_ActorUserId",
                schema: "bkg",
                table: "BookingStatusHistory",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingStatusHistory_BookingId_OccurredAt",
                schema: "bkg",
                table: "BookingStatusHistory",
                columns: new[] { "BookingId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BookingStatusHistory_ReasonCodeId",
                schema: "bkg",
                table: "BookingStatusHistory",
                column: "ReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Status_NextAttemptAt",
                schema: "com",
                table: "OutboxMessages",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "UX_OutboxMessages_IdempotencyKey",
                schema: "com",
                table: "OutboxMessages",
                column: "IdempotencyKey",
                unique: true);

            // Append-only tables: a trigger rejects DELETE and changes to protected columns.
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [bkg].[TR_BookingStatusHistory_AppendOnly] ON [bkg].[BookingStatusHistory] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''bkg.BookingStatusHistory is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([BookingId]) OR UPDATE([FromStatus]) OR UPDATE([ToStatus]) OR UPDATE([Action]) OR UPDATE([ActorUserId]) OR UPDATE([ActorRole]) OR UPDATE([ReasonCodeId]) OR UPDATE([Note]) OR UPDATE([OccurredAt]) OR UPDATE([CorrelationId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''bkg.BookingStatusHistory is append-only: rows cannot be changed.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [bkg].[TR_BookingStatusHistory_AppendOnly];");

            migrationBuilder.DropTable(
                name: "BookingFiles",
                schema: "bkg");

            migrationBuilder.DropTable(
                name: "BookingStatusHistory",
                schema: "bkg");

            migrationBuilder.DropTable(
                name: "OutboxMessages",
                schema: "com");

            migrationBuilder.DropTable(
                name: "Bookings",
                schema: "bkg");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReasonCodes_ListCode",
                schema: "ops",
                table: "ReasonCodes");

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 36);

            migrationBuilder.DeleteData(
                schema: "ops",
                table: "ReasonCodes",
                keyColumn: "Id",
                keyValue: 37);

            migrationBuilder.DropSequence(
                name: "BookingNumberSeq",
                schema: "bkg");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReasonCodes_ListCode",
                schema: "ops",
                table: "ReasonCodes",
                sql: "[ListCode] IN ('customer-cancel', 'provider-reject', 'provider-cancel', 'problem-report', 'contact-support', 'kyc-decision', 'restriction', 'review-hide', 'refund', 'admin-cancel', 'quote-reject', 'message-report', 'company-member-unavailable', 'support-escalation')");
        }
    }
}
