using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Payments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "pay");

            migrationBuilder.CreateSequence(
                name: "ReceiptNumberSeq",
                schema: "pay",
                startValue: 10001L);

            migrationBuilder.CreateTable(
                name: "Commissions",
                schema: "pay",
                columns: table => new
                {
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    CommissionPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CommissionAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CollectionMethod = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Commissions", x => x.BookingId);
                    table.CheckConstraint("CK_Commissions_Amounts", "[GrossAmount] >= 0 AND [CommissionAmount] >= 0 AND [NetAmount] = [GrossAmount] - [CommissionAmount]");
                    table.CheckConstraint("CK_Commissions_CollectionMethod", "[CollectionMethod] IN ('DeductedFromOnline', 'OwedFromCash')");
                    table.CheckConstraint("CK_Commissions_CommissionPercent", "[CommissionPercent] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_Commissions_Status", "[Status] IN ('Pending', 'Settled', 'Reversed')");
                    table.ForeignKey(
                        name: "FK_Commissions_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LedgerAccounts",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AccountType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerAccounts", x => x.Id);
                    table.CheckConstraint("CK_LedgerAccounts_AccountType", "[AccountType] IN ('PaymentClearing', 'CustomerReceivable', 'ProviderPayable', 'ProviderCashCommissionDue', 'PlatformCommission', 'RefundsPayable', 'CashHeldByProvider', 'PlatformBank', 'PlatformRefundExpense')");
                    table.CheckConstraint("CK_LedgerAccounts_Owner", "([AccountType] IN ('ProviderPayable', 'ProviderCashCommissionDue', 'CashHeldByProvider') AND [ProviderId] IS NOT NULL) OR ([AccountType] NOT IN ('ProviderPayable', 'ProviderCashCommissionDue', 'CashHeldByProvider') AND [ProviderId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_LedgerAccounts_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    Purpose = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Method = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Gateway = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    CashRecordedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CashRecordedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    CashRecordedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CustomerConfirmedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CustomerConfirmedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IdempotencyKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    ReceiptNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    PaidAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.CheckConstraint("CK_Payments_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_Payments_CashRecorded", "([CashRecordedAmount] IS NULL AND [CashRecordedByUserId] IS NULL AND [CashRecordedAt] IS NULL) OR ([CashRecordedAmount] > 0 AND [CashRecordedByUserId] IS NOT NULL AND [CashRecordedAt] IS NOT NULL)");
                    table.CheckConstraint("CK_Payments_CustomerConfirmed", "([CustomerConfirmedAmount] IS NULL AND [CustomerConfirmedAt] IS NULL) OR ([CustomerConfirmedAmount] > 0 AND [CustomerConfirmedAt] IS NOT NULL)");
                    table.CheckConstraint("CK_Payments_Gateway", "[Gateway] IS NULL OR [Gateway] IN ('TestGateway', 'eSewa', 'Khalti')");
                    table.CheckConstraint("CK_Payments_Method", "[Method] IN ('Cash', 'Online')");
                    table.CheckConstraint("CK_Payments_MethodGateway", "([Method] = 'Online' AND [Gateway] IS NOT NULL) OR ([Method] = 'Cash' AND [Gateway] IS NULL AND [VerifiedAt] IS NULL)");
                    table.CheckConstraint("CK_Payments_Paid", "[Status] IN ('Pending', 'Failed', 'CashMismatch') OR ([ReceiptNumber] IS NOT NULL AND [PaidAt] IS NOT NULL)");
                    table.CheckConstraint("CK_Payments_Purpose", "[Purpose] IN ('BookingPayment', 'CancellationFee', 'InspectionFee')");
                    table.CheckConstraint("CK_Payments_Status", "[Status] IN ('Pending', 'Paid', 'Failed', 'CashMismatch', 'Refunded', 'PartiallyRefunded')");
                    table.ForeignKey(
                        name: "FK_Payments_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Users_CashRecordedByUserId",
                        column: x => x.CashRecordedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayoutAccounts",
                schema: "prv",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    Method = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    AccountHolderName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BankOrWalletName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BranchName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AccountNumberEncrypted = table.Column<byte[]>(type: "varbinary(256)", maxLength: 256, nullable: false),
                    AccountNumberLast4 = table.Column<string>(type: "char(4)", unicode: false, fixedLength: true, maxLength: 4, nullable: false),
                    HolderNameMismatch = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayoutAccounts", x => x.Id);
                    table.CheckConstraint("CK_PayoutAccounts_AccountNumberLast4", "LEN([AccountNumberLast4]) = 4");
                    table.CheckConstraint("CK_PayoutAccounts_Method", "[Method] IN ('BankTransfer', 'Wallet')");
                    table.CheckConstraint("CK_PayoutAccounts_Status", "[Status] IN ('PendingReview', 'Active', 'Replaced', 'Rejected')");
                    table.ForeignKey(
                        name: "FK_PayoutAccounts_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayoutRuns",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ApprovedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayoutRuns", x => x.Id);
                    table.CheckConstraint("CK_PayoutRuns_Status", "[Status] IN ('Draft', 'Approved', 'Paid', 'PartlyFailed', 'Cancelled')");
                    table.CheckConstraint("CK_PayoutRuns_Week", "DATEDIFF(day, [PeriodStart], [PeriodEnd]) = 6");
                    table.ForeignKey(
                        name: "FK_PayoutRuns_Users_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaymentId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Gateway = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    GatewayReference = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransactions", x => x.Id);
                    table.CheckConstraint("CK_PaymentTransactions_Gateway", "[Gateway] IN ('TestGateway', 'eSewa', 'Khalti')");
                    table.CheckConstraint("CK_PaymentTransactions_Kind", "[Kind] IN ('Initiate', 'Redirect', 'Callback', 'Verify', 'Refund')");
                    table.CheckConstraint("CK_PaymentTransactions_PayloadJson", "[PayloadJson] IS NULL OR ISJSON([PayloadJson]) = 1");
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "pay",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationExceptions",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Gateway = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    GatewayReference = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    PaymentId = table.Column<long>(type: "bigint", nullable: true),
                    ExceptionType = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    PlatformAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    GatewayAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ResolvedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationExceptions", x => x.Id);
                    table.CheckConstraint("CK_ReconciliationExceptions_ExceptionType", "[ExceptionType] IN ('MissingOnPlatform', 'MissingAtProvider', 'AmountMismatch', 'StatusMismatch', 'CashMismatch')");
                    table.CheckConstraint("CK_ReconciliationExceptions_Gateway", "[Gateway] IS NULL OR [Gateway] IN ('TestGateway', 'eSewa', 'Khalti')");
                    table.CheckConstraint("CK_ReconciliationExceptions_Resolved", "[Status] = 'Open' OR [ResolvedByUserId] IS NOT NULL");
                    table.CheckConstraint("CK_ReconciliationExceptions_Status", "[Status] IN ('Open', 'Resolved', 'Ignored')");
                    table.ForeignKey(
                        name: "FK_ReconciliationExceptions_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "pay",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationExceptions_Users_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Refunds",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<long>(type: "bigint", nullable: false),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    CaseId = table.Column<long>(type: "bigint", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Method = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ManualTransferRef = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    FaultParty = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ApprovedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RecoverFromProvider = table.Column<bool>(type: "bit", nullable: false),
                    ReasonCodeId = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Refunds", x => x.Id);
                    table.CheckConstraint("CK_Refunds_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_Refunds_Approved", "([ApprovedByUserId] IS NULL AND [ApprovedAt] IS NULL) OR ([ApprovedByUserId] IS NOT NULL AND [ApprovedAt] IS NOT NULL)");
                    table.CheckConstraint("CK_Refunds_FaultParty", "[FaultParty] IN ('Provider', 'Platform')");
                    table.CheckConstraint("CK_Refunds_Method", "[Method] IN ('ProviderReversal', 'ManualTransfer')");
                    table.CheckConstraint("CK_Refunds_Status", "[Status] IN ('Requested', 'Approved', 'Declined', 'Processed', 'Failed')");
                    table.ForeignKey(
                        name: "FK_Refunds_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Refunds_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "trs",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Refunds_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "pay",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Refunds_ReasonCodes_ReasonCodeId",
                        column: x => x.ReasonCodeId,
                        principalSchema: "ops",
                        principalTable: "ReasonCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Refunds_Users_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payouts",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayoutRunId = table.Column<int>(type: "int", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    PayoutAccountId = table.Column<long>(type: "bigint", nullable: true),
                    GrossPayable = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CashCommissionDeducted = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RefundRecoveryDeducted = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    TransferRef = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    PaidAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payouts", x => x.Id);
                    table.CheckConstraint("CK_Payouts_Account", "[PayoutAccountId] IS NOT NULL OR [Status] = 'Held'");
                    table.CheckConstraint("CK_Payouts_Amount", "[Amount] = [GrossPayable] - [CashCommissionDeducted] - [RefundRecoveryDeducted] AND [CashCommissionDeducted] >= 0 AND [RefundRecoveryDeducted] >= 0");
                    table.CheckConstraint("CK_Payouts_Paid", "[Status] <> 'Paid' OR ([TransferRef] IS NOT NULL AND [PaidAt] IS NOT NULL)");
                    table.CheckConstraint("CK_Payouts_Status", "[Status] IN ('Pending', 'Paid', 'Failed', 'Held')");
                    table.ForeignKey(
                        name: "FK_Payouts_PayoutAccounts_PayoutAccountId",
                        column: x => x.PayoutAccountId,
                        principalSchema: "prv",
                        principalTable: "PayoutAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payouts_PayoutRuns_PayoutRunId",
                        column: x => x.PayoutRunId,
                        principalSchema: "pay",
                        principalTable: "PayoutRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payouts_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashCommissionSettlements",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderId = table.Column<long>(type: "bigint", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Method = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    PayoutId = table.Column<long>(type: "bigint", nullable: true),
                    Reference = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    RecordedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashCommissionSettlements", x => x.Id);
                    table.CheckConstraint("CK_CashCommissionSettlements_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_CashCommissionSettlements_Method", "[Method] IN ('DeductedFromPayout', 'BankTransfer', 'Wallet', 'CashAtOffice')");
                    table.CheckConstraint("CK_CashCommissionSettlements_Payout", "([Method] = 'DeductedFromPayout' AND [PayoutId] IS NOT NULL) OR ([Method] <> 'DeductedFromPayout' AND [PayoutId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_CashCommissionSettlements_Payouts_PayoutId",
                        column: x => x.PayoutId,
                        principalSchema: "pay",
                        principalTable: "Payouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashCommissionSettlements_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "prv",
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashCommissionSettlements_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "idn",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LedgerEntries",
                schema: "pay",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    Debit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Credit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BookingId = table.Column<long>(type: "bigint", nullable: true),
                    PaymentId = table.Column<long>(type: "bigint", nullable: true),
                    RefundId = table.Column<long>(type: "bigint", nullable: true),
                    PayoutId = table.Column<long>(type: "bigint", nullable: true),
                    SettlementId = table.Column<long>(type: "bigint", nullable: true),
                    ReversesEntryId = table.Column<long>(type: "bigint", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    PostedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())"),
                    CreatedByUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerEntries", x => x.Id);
                    table.CheckConstraint("CK_LedgerEntries_DebitCredit", "[Debit] >= 0 AND [Credit] >= 0 AND ([Debit] = 0 OR [Credit] = 0) AND [Debit] + [Credit] > 0");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "bkg",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerEntries_CashCommissionSettlements_SettlementId",
                        column: x => x.SettlementId,
                        principalSchema: "pay",
                        principalTable: "CashCommissionSettlements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerEntries_LedgerAccounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "pay",
                        principalTable: "LedgerAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerEntries_LedgerEntries_ReversesEntryId",
                        column: x => x.ReversesEntryId,
                        principalSchema: "pay",
                        principalTable: "LedgerEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerEntries_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "pay",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerEntries_Payouts_PayoutId",
                        column: x => x.PayoutId,
                        principalSchema: "pay",
                        principalTable: "Payouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerEntries_Refunds_RefundId",
                        column: x => x.RefundId,
                        principalSchema: "pay",
                        principalTable: "Refunds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CashCommissionSettlements_PayoutId",
                schema: "pay",
                table: "CashCommissionSettlements",
                column: "PayoutId");

            migrationBuilder.CreateIndex(
                name: "IX_CashCommissionSettlements_ProviderId",
                schema: "pay",
                table: "CashCommissionSettlements",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_CashCommissionSettlements_RecordedByUserId",
                schema: "pay",
                table: "CashCommissionSettlements",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_CashCommissionSettlements_PublicId",
                schema: "pay",
                table: "CashCommissionSettlements",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LedgerAccounts_ProviderId",
                schema: "pay",
                table: "LedgerAccounts",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "UX_LedgerAccounts_AccountType_ProviderId",
                schema: "pay",
                table: "LedgerAccounts",
                columns: new[] { "AccountType", "ProviderId" },
                unique: true,
                filter: "[ProviderId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_AccountId_PostedAt",
                schema: "pay",
                table: "LedgerEntries",
                columns: new[] { "AccountId", "PostedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_BookingId",
                schema: "pay",
                table: "LedgerEntries",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_JournalId",
                schema: "pay",
                table: "LedgerEntries",
                column: "JournalId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_PaymentId",
                schema: "pay",
                table: "LedgerEntries",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_PayoutId",
                schema: "pay",
                table: "LedgerEntries",
                column: "PayoutId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_RefundId",
                schema: "pay",
                table: "LedgerEntries",
                column: "RefundId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_SettlementId",
                schema: "pay",
                table: "LedgerEntries",
                column: "SettlementId");

            migrationBuilder.CreateIndex(
                name: "UX_LedgerEntries_PublicId",
                schema: "pay",
                table: "LedgerEntries",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_LedgerEntries_ReversesEntryId",
                schema: "pay",
                table: "LedgerEntries",
                column: "ReversesEntryId",
                unique: true,
                filter: "[ReversesEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CashRecordedByUserId",
                schema: "pay",
                table: "Payments",
                column: "CashRecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Payments_BookingId_Purpose_Live",
                schema: "pay",
                table: "Payments",
                columns: new[] { "BookingId", "Purpose" },
                unique: true,
                filter: "[Status] IN ('Pending', 'Paid', 'CashMismatch')");

            migrationBuilder.CreateIndex(
                name: "UX_Payments_IdempotencyKey",
                schema: "pay",
                table: "Payments",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Payments_PublicId",
                schema: "pay",
                table: "Payments",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Payments_ReceiptNumber",
                schema: "pay",
                table: "Payments",
                column: "ReceiptNumber",
                unique: true,
                filter: "[ReceiptNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_PaymentId",
                schema: "pay",
                table: "PaymentTransactions",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "UX_PaymentTransactions_Gateway_Reference_Kind",
                schema: "pay",
                table: "PaymentTransactions",
                columns: new[] { "Gateway", "GatewayReference", "Kind" },
                unique: true,
                filter: "[GatewayReference] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_PayoutAccounts_ProviderId_Active",
                schema: "prv",
                table: "PayoutAccounts",
                column: "ProviderId",
                unique: true,
                filter: "[Status] = 'Active'");

            migrationBuilder.CreateIndex(
                name: "UX_PayoutAccounts_PublicId",
                schema: "prv",
                table: "PayoutAccounts",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayoutRuns_ApprovedByUserId",
                schema: "pay",
                table: "PayoutRuns",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_PayoutRuns_Period",
                schema: "pay",
                table: "PayoutRuns",
                columns: new[] { "PeriodStart", "PeriodEnd" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PayoutRuns_PublicId",
                schema: "pay",
                table: "PayoutRuns",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_PayoutAccountId",
                schema: "pay",
                table: "Payouts",
                column: "PayoutAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_ProviderId",
                schema: "pay",
                table: "Payouts",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "UX_Payouts_PublicId",
                schema: "pay",
                table: "Payouts",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Payouts_Run_Provider",
                schema: "pay",
                table: "Payouts",
                columns: new[] { "PayoutRunId", "ProviderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationExceptions_PaymentId",
                schema: "pay",
                table: "ReconciliationExceptions",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationExceptions_ResolvedByUserId",
                schema: "pay",
                table: "ReconciliationExceptions",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationExceptions_Status_RunDate",
                schema: "pay",
                table: "ReconciliationExceptions",
                columns: new[] { "Status", "RunDate" });

            migrationBuilder.CreateIndex(
                name: "UX_ReconciliationExceptions_PublicId",
                schema: "pay",
                table: "ReconciliationExceptions",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_ApprovedByUserId",
                schema: "pay",
                table: "Refunds",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_BookingId",
                schema: "pay",
                table: "Refunds",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_CaseId",
                schema: "pay",
                table: "Refunds",
                column: "CaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_PaymentId",
                schema: "pay",
                table: "Refunds",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_Refunds_ReasonCodeId",
                schema: "pay",
                table: "Refunds",
                column: "ReasonCodeId");

            migrationBuilder.CreateIndex(
                name: "UX_Refunds_PublicId",
                schema: "pay",
                table: "Refunds",
                column: "PublicId",
                unique: true);

            // Append-only tables: a trigger rejects DELETE and changes to protected columns.
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [pay].[TR_PaymentTransactions_AppendOnly] ON [pay].[PaymentTransactions] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''pay.PaymentTransactions is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([PaymentId]) OR UPDATE([Kind]) OR UPDATE([Gateway]) OR UPDATE([GatewayReference]) OR UPDATE([Status]) OR UPDATE([Amount]) OR UPDATE([PayloadJson]) OR UPDATE([ReceivedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''pay.PaymentTransactions is append-only: rows cannot be changed.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [pay].[TR_LedgerEntries_AppendOnly] ON [pay].[LedgerEntries] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''pay.LedgerEntries is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([JournalId]) OR UPDATE([PublicId]) OR UPDATE([AccountId]) OR UPDATE([Debit]) OR UPDATE([Credit]) OR UPDATE([BookingId]) OR UPDATE([PaymentId]) OR UPDATE([RefundId]) OR UPDATE([PayoutId]) OR UPDATE([SettlementId]) OR UPDATE([ReversesEntryId]) OR UPDATE([Description]) OR UPDATE([PostedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''pay.LedgerEntries is append-only: rows cannot be changed.'', 1;
END')");

            // The platform's own ledger accounts (provider accounts are made on first use).
            migrationBuilder.Sql(@"INSERT INTO [pay].[LedgerAccounts] ([AccountType], [ProviderId])
SELECT v.[AccountType], NULL FROM (VALUES ('PaymentClearing'), ('CustomerReceivable'), ('PlatformCommission'),
    ('RefundsPayable'), ('PlatformBank'), ('PlatformRefundExpense')) AS v([AccountType])
WHERE NOT EXISTS (SELECT 1 FROM [pay].[LedgerAccounts] a WHERE a.[AccountType] = v.[AccountType] AND a.[ProviderId] IS NULL);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [pay].[TR_PaymentTransactions_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [pay].[TR_LedgerEntries_AppendOnly];");

            migrationBuilder.DropTable(
                name: "Commissions",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "LedgerEntries",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "PaymentTransactions",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "ReconciliationExceptions",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "CashCommissionSettlements",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "LedgerAccounts",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "Refunds",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "Payouts",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "Payments",
                schema: "pay");

            migrationBuilder.DropTable(
                name: "PayoutAccounts",
                schema: "prv");

            migrationBuilder.DropTable(
                name: "PayoutRuns",
                schema: "pay");

            migrationBuilder.DropSequence(
                name: "ReceiptNumberSeq",
                schema: "pay");
        }
    }
}
