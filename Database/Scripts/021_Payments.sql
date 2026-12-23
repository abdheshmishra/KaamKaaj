BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    IF SCHEMA_ID(N'pay') IS NULL EXEC(N'CREATE SCHEMA [pay];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE SEQUENCE [pay].[ReceiptNumberSeq] START WITH 10001 INCREMENT BY 1 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[Commissions] (
        [BookingId] bigint NOT NULL,
        [CommissionPercent] decimal(5,2) NOT NULL,
        [GrossAmount] decimal(18,2) NOT NULL,
        [CommissionAmount] decimal(18,2) NOT NULL,
        [NetAmount] decimal(18,2) NOT NULL,
        [CollectionMethod] varchar(30) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Commissions] PRIMARY KEY ([BookingId]),
        CONSTRAINT [CK_Commissions_Amounts] CHECK ([GrossAmount] >= 0 AND [CommissionAmount] >= 0 AND [NetAmount] = [GrossAmount] - [CommissionAmount]),
        CONSTRAINT [CK_Commissions_CollectionMethod] CHECK ([CollectionMethod] IN ('DeductedFromOnline', 'OwedFromCash')),
        CONSTRAINT [CK_Commissions_CommissionPercent] CHECK ([CommissionPercent] BETWEEN 0 AND 100),
        CONSTRAINT [CK_Commissions_Status] CHECK ([Status] IN ('Pending', 'Settled', 'Reversed')),
        CONSTRAINT [FK_Commissions_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[LedgerAccounts] (
        [Id] int NOT NULL IDENTITY,
        [AccountType] varchar(30) NOT NULL,
        [ProviderId] bigint NULL,
        CONSTRAINT [PK_LedgerAccounts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LedgerAccounts_AccountType] CHECK ([AccountType] IN ('PaymentClearing', 'CustomerReceivable', 'ProviderPayable', 'ProviderCashCommissionDue', 'PlatformCommission', 'RefundsPayable', 'CashHeldByProvider', 'PlatformBank', 'PlatformRefundExpense')),
        CONSTRAINT [CK_LedgerAccounts_Owner] CHECK (([AccountType] IN ('ProviderPayable', 'ProviderCashCommissionDue', 'CashHeldByProvider') AND [ProviderId] IS NOT NULL) OR ([AccountType] NOT IN ('ProviderPayable', 'ProviderCashCommissionDue', 'CashHeldByProvider') AND [ProviderId] IS NULL)),
        CONSTRAINT [FK_LedgerAccounts_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[Payments] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [BookingId] bigint NOT NULL,
        [Purpose] varchar(30) NOT NULL,
        [Method] varchar(30) NOT NULL,
        [Gateway] varchar(30) NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [CashRecordedAmount] decimal(18,2) NULL,
        [CashRecordedByUserId] bigint NULL,
        [CashRecordedAt] datetime2(3) NULL,
        [CustomerConfirmedAmount] decimal(18,2) NULL,
        [CustomerConfirmedAt] datetime2(3) NULL,
        [VerifiedAt] datetime2(3) NULL,
        [IdempotencyKey] varchar(64) NOT NULL,
        [ReceiptNumber] varchar(20) NULL,
        [PaidAt] datetime2(3) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Payments_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_Payments_CashRecorded] CHECK (([CashRecordedAmount] IS NULL AND [CashRecordedByUserId] IS NULL AND [CashRecordedAt] IS NULL) OR ([CashRecordedAmount] > 0 AND [CashRecordedByUserId] IS NOT NULL AND [CashRecordedAt] IS NOT NULL)),
        CONSTRAINT [CK_Payments_CustomerConfirmed] CHECK (([CustomerConfirmedAmount] IS NULL AND [CustomerConfirmedAt] IS NULL) OR ([CustomerConfirmedAmount] > 0 AND [CustomerConfirmedAt] IS NOT NULL)),
        CONSTRAINT [CK_Payments_Gateway] CHECK ([Gateway] IS NULL OR [Gateway] IN ('TestGateway', 'eSewa', 'Khalti')),
        CONSTRAINT [CK_Payments_Method] CHECK ([Method] IN ('Cash', 'Online')),
        CONSTRAINT [CK_Payments_MethodGateway] CHECK (([Method] = 'Online' AND [Gateway] IS NOT NULL) OR ([Method] = 'Cash' AND [Gateway] IS NULL AND [VerifiedAt] IS NULL)),
        CONSTRAINT [CK_Payments_Paid] CHECK ([Status] IN ('Pending', 'Failed', 'CashMismatch') OR ([ReceiptNumber] IS NOT NULL AND [PaidAt] IS NOT NULL)),
        CONSTRAINT [CK_Payments_Purpose] CHECK ([Purpose] IN ('BookingPayment', 'CancellationFee', 'InspectionFee')),
        CONSTRAINT [CK_Payments_Status] CHECK ([Status] IN ('Pending', 'Paid', 'Failed', 'CashMismatch', 'Refunded', 'PartiallyRefunded')),
        CONSTRAINT [FK_Payments_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Payments_Users_CashRecordedByUserId] FOREIGN KEY ([CashRecordedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [prv].[PayoutAccounts] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [ProviderId] bigint NOT NULL,
        [Method] varchar(30) NOT NULL,
        [AccountHolderName] nvarchar(150) NOT NULL,
        [BankOrWalletName] nvarchar(100) NOT NULL,
        [BranchName] nvarchar(100) NULL,
        [AccountNumberEncrypted] varbinary(256) NOT NULL,
        [AccountNumberLast4] char(4) NOT NULL,
        [HolderNameMismatch] bit NOT NULL,
        [Status] varchar(30) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_PayoutAccounts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PayoutAccounts_AccountNumberLast4] CHECK (LEN([AccountNumberLast4]) = 4),
        CONSTRAINT [CK_PayoutAccounts_Method] CHECK ([Method] IN ('BankTransfer', 'Wallet')),
        CONSTRAINT [CK_PayoutAccounts_Status] CHECK ([Status] IN ('PendingReview', 'Active', 'Replaced', 'Rejected')),
        CONSTRAINT [FK_PayoutAccounts_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[PayoutRuns] (
        [Id] int NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [Status] varchar(30) NOT NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedAt] datetime2(3) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_PayoutRuns] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PayoutRuns_Status] CHECK ([Status] IN ('Draft', 'Approved', 'Paid', 'PartlyFailed', 'Cancelled')),
        CONSTRAINT [CK_PayoutRuns_Week] CHECK (DATEDIFF(day, [PeriodStart], [PeriodEnd]) = 6),
        CONSTRAINT [FK_PayoutRuns_Users_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[PaymentTransactions] (
        [Id] bigint NOT NULL IDENTITY,
        [PaymentId] bigint NOT NULL,
        [Kind] varchar(30) NOT NULL,
        [Gateway] varchar(30) NOT NULL,
        [GatewayReference] varchar(100) NULL,
        [Status] varchar(30) NOT NULL,
        [Amount] decimal(18,2) NULL,
        [PayloadJson] nvarchar(max) NULL,
        [ReceivedAt] datetime2(3) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_PaymentTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PaymentTransactions_Gateway] CHECK ([Gateway] IN ('TestGateway', 'eSewa', 'Khalti')),
        CONSTRAINT [CK_PaymentTransactions_Kind] CHECK ([Kind] IN ('Initiate', 'Redirect', 'Callback', 'Verify', 'Refund')),
        CONSTRAINT [CK_PaymentTransactions_PayloadJson] CHECK ([PayloadJson] IS NULL OR ISJSON([PayloadJson]) = 1),
        CONSTRAINT [FK_PaymentTransactions_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [pay].[Payments] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[ReconciliationExceptions] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [RunDate] date NOT NULL,
        [Gateway] varchar(30) NULL,
        [GatewayReference] varchar(100) NULL,
        [PaymentId] bigint NULL,
        [ExceptionType] varchar(30) NOT NULL,
        [PlatformAmount] decimal(18,2) NULL,
        [GatewayAmount] decimal(18,2) NULL,
        [Status] varchar(30) NOT NULL,
        [ResolvedByUserId] bigint NULL,
        [ResolutionNote] nvarchar(500) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_ReconciliationExceptions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ReconciliationExceptions_ExceptionType] CHECK ([ExceptionType] IN ('MissingOnPlatform', 'MissingAtProvider', 'AmountMismatch', 'StatusMismatch', 'CashMismatch')),
        CONSTRAINT [CK_ReconciliationExceptions_Gateway] CHECK ([Gateway] IS NULL OR [Gateway] IN ('TestGateway', 'eSewa', 'Khalti')),
        CONSTRAINT [CK_ReconciliationExceptions_Resolved] CHECK ([Status] = 'Open' OR [ResolvedByUserId] IS NOT NULL),
        CONSTRAINT [CK_ReconciliationExceptions_Status] CHECK ([Status] IN ('Open', 'Resolved', 'Ignored')),
        CONSTRAINT [FK_ReconciliationExceptions_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [pay].[Payments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReconciliationExceptions_Users_ResolvedByUserId] FOREIGN KEY ([ResolvedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[Refunds] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [PaymentId] bigint NOT NULL,
        [BookingId] bigint NOT NULL,
        [CaseId] bigint NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Method] varchar(30) NOT NULL,
        [ManualTransferRef] varchar(100) NULL,
        [Status] varchar(30) NOT NULL,
        [FaultParty] varchar(30) NOT NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedAt] datetime2(3) NULL,
        [ProcessedAt] datetime2(3) NULL,
        [RecoverFromProvider] bit NOT NULL,
        [ReasonCodeId] int NULL,
        [Note] nvarchar(500) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Refunds] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Refunds_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_Refunds_Approved] CHECK (([ApprovedByUserId] IS NULL AND [ApprovedAt] IS NULL) OR ([ApprovedByUserId] IS NOT NULL AND [ApprovedAt] IS NOT NULL)),
        CONSTRAINT [CK_Refunds_FaultParty] CHECK ([FaultParty] IN ('Provider', 'Platform')),
        CONSTRAINT [CK_Refunds_Method] CHECK ([Method] IN ('ProviderReversal', 'ManualTransfer')),
        CONSTRAINT [CK_Refunds_Status] CHECK ([Status] IN ('Requested', 'Approved', 'Declined', 'Processed', 'Failed')),
        CONSTRAINT [FK_Refunds_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Refunds_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [trs].[Cases] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Refunds_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [pay].[Payments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Refunds_ReasonCodes_ReasonCodeId] FOREIGN KEY ([ReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Refunds_Users_ApprovedByUserId] FOREIGN KEY ([ApprovedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[Payouts] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [PayoutRunId] int NOT NULL,
        [ProviderId] bigint NOT NULL,
        [PayoutAccountId] bigint NULL,
        [GrossPayable] decimal(18,2) NOT NULL,
        [CashCommissionDeducted] decimal(18,2) NOT NULL,
        [RefundRecoveryDeducted] decimal(18,2) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [TransferRef] varchar(100) NULL,
        [PaidAt] datetime2(3) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Payouts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Payouts_Account] CHECK ([PayoutAccountId] IS NOT NULL OR [Status] = 'Held'),
        CONSTRAINT [CK_Payouts_Amount] CHECK ([Amount] = [GrossPayable] - [CashCommissionDeducted] - [RefundRecoveryDeducted] AND [CashCommissionDeducted] >= 0 AND [RefundRecoveryDeducted] >= 0),
        CONSTRAINT [CK_Payouts_Paid] CHECK ([Status] <> 'Paid' OR ([TransferRef] IS NOT NULL AND [PaidAt] IS NOT NULL)),
        CONSTRAINT [CK_Payouts_Status] CHECK ([Status] IN ('Pending', 'Paid', 'Failed', 'Held')),
        CONSTRAINT [FK_Payouts_PayoutAccounts_PayoutAccountId] FOREIGN KEY ([PayoutAccountId]) REFERENCES [prv].[PayoutAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Payouts_PayoutRuns_PayoutRunId] FOREIGN KEY ([PayoutRunId]) REFERENCES [pay].[PayoutRuns] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Payouts_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[CashCommissionSettlements] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [ProviderId] bigint NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Method] varchar(30) NOT NULL,
        [PayoutId] bigint NULL,
        [Reference] varchar(100) NULL,
        [RecordedByUserId] bigint NOT NULL,
        [RecordedAt] datetime2(3) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_CashCommissionSettlements] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CashCommissionSettlements_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_CashCommissionSettlements_Method] CHECK ([Method] IN ('DeductedFromPayout', 'BankTransfer', 'Wallet', 'CashAtOffice')),
        CONSTRAINT [CK_CashCommissionSettlements_Payout] CHECK (([Method] = 'DeductedFromPayout' AND [PayoutId] IS NOT NULL) OR ([Method] <> 'DeductedFromPayout' AND [PayoutId] IS NULL)),
        CONSTRAINT [FK_CashCommissionSettlements_Payouts_PayoutId] FOREIGN KEY ([PayoutId]) REFERENCES [pay].[Payouts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CashCommissionSettlements_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CashCommissionSettlements_Users_RecordedByUserId] FOREIGN KEY ([RecordedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE TABLE [pay].[LedgerEntries] (
        [Id] bigint NOT NULL IDENTITY,
        [JournalId] uniqueidentifier NOT NULL,
        [PublicId] uniqueidentifier NOT NULL,
        [AccountId] int NOT NULL,
        [Debit] decimal(18,2) NOT NULL,
        [Credit] decimal(18,2) NOT NULL,
        [BookingId] bigint NULL,
        [PaymentId] bigint NULL,
        [RefundId] bigint NULL,
        [PayoutId] bigint NULL,
        [SettlementId] bigint NULL,
        [ReversesEntryId] bigint NULL,
        [Description] nvarchar(300) NOT NULL,
        [PostedAt] datetime2(3) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_LedgerEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LedgerEntries_DebitCredit] CHECK ([Debit] >= 0 AND [Credit] >= 0 AND ([Debit] = 0 OR [Credit] = 0) AND [Debit] + [Credit] > 0),
        CONSTRAINT [FK_LedgerEntries_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LedgerEntries_CashCommissionSettlements_SettlementId] FOREIGN KEY ([SettlementId]) REFERENCES [pay].[CashCommissionSettlements] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LedgerEntries_LedgerAccounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [pay].[LedgerAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LedgerEntries_LedgerEntries_ReversesEntryId] FOREIGN KEY ([ReversesEntryId]) REFERENCES [pay].[LedgerEntries] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LedgerEntries_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [pay].[Payments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LedgerEntries_Payouts_PayoutId] FOREIGN KEY ([PayoutId]) REFERENCES [pay].[Payouts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LedgerEntries_Refunds_RefundId] FOREIGN KEY ([RefundId]) REFERENCES [pay].[Refunds] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_CashCommissionSettlements_PayoutId] ON [pay].[CashCommissionSettlements] ([PayoutId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_CashCommissionSettlements_ProviderId] ON [pay].[CashCommissionSettlements] ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_CashCommissionSettlements_RecordedByUserId] ON [pay].[CashCommissionSettlements] ([RecordedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CashCommissionSettlements_PublicId] ON [pay].[CashCommissionSettlements] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerAccounts_ProviderId] ON [pay].[LedgerAccounts] ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_LedgerAccounts_AccountType_ProviderId] ON [pay].[LedgerAccounts] ([AccountType], [ProviderId]) WHERE [ProviderId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_AccountId_PostedAt] ON [pay].[LedgerEntries] ([AccountId], [PostedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_BookingId] ON [pay].[LedgerEntries] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_JournalId] ON [pay].[LedgerEntries] ([JournalId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_PaymentId] ON [pay].[LedgerEntries] ([PaymentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_PayoutId] ON [pay].[LedgerEntries] ([PayoutId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_RefundId] ON [pay].[LedgerEntries] ([RefundId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_SettlementId] ON [pay].[LedgerEntries] ([SettlementId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_LedgerEntries_PublicId] ON [pay].[LedgerEntries] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_LedgerEntries_ReversesEntryId] ON [pay].[LedgerEntries] ([ReversesEntryId]) WHERE [ReversesEntryId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Payments_CashRecordedByUserId] ON [pay].[Payments] ([CashRecordedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Payments_BookingId_Purpose_Live] ON [pay].[Payments] ([BookingId], [Purpose]) WHERE [Status] IN (''Pending'', ''Paid'', ''CashMismatch'')');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Payments_IdempotencyKey] ON [pay].[Payments] ([IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Payments_PublicId] ON [pay].[Payments] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Payments_ReceiptNumber] ON [pay].[Payments] ([ReceiptNumber]) WHERE [ReceiptNumber] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_PaymentTransactions_PaymentId] ON [pay].[PaymentTransactions] ([PaymentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_PaymentTransactions_Gateway_Reference_Kind] ON [pay].[PaymentTransactions] ([Gateway], [GatewayReference], [Kind]) WHERE [GatewayReference] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_PayoutAccounts_ProviderId_Active] ON [prv].[PayoutAccounts] ([ProviderId]) WHERE [Status] = ''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_PayoutAccounts_PublicId] ON [prv].[PayoutAccounts] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_PayoutRuns_ApprovedByUserId] ON [pay].[PayoutRuns] ([ApprovedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_PayoutRuns_Period] ON [pay].[PayoutRuns] ([PeriodStart], [PeriodEnd]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_PayoutRuns_PublicId] ON [pay].[PayoutRuns] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Payouts_PayoutAccountId] ON [pay].[Payouts] ([PayoutAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Payouts_ProviderId] ON [pay].[Payouts] ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Payouts_PublicId] ON [pay].[Payouts] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Payouts_Run_Provider] ON [pay].[Payouts] ([PayoutRunId], [ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_ReconciliationExceptions_PaymentId] ON [pay].[ReconciliationExceptions] ([PaymentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_ReconciliationExceptions_ResolvedByUserId] ON [pay].[ReconciliationExceptions] ([ResolvedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_ReconciliationExceptions_Status_RunDate] ON [pay].[ReconciliationExceptions] ([Status], [RunDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ReconciliationExceptions_PublicId] ON [pay].[ReconciliationExceptions] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Refunds_ApprovedByUserId] ON [pay].[Refunds] ([ApprovedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Refunds_BookingId] ON [pay].[Refunds] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Refunds_CaseId] ON [pay].[Refunds] ([CaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Refunds_PaymentId] ON [pay].[Refunds] ([PaymentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE INDEX [IX_Refunds_ReasonCodeId] ON [pay].[Refunds] ([ReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Refunds_PublicId] ON [pay].[Refunds] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [pay].[TR_PaymentTransactions_AppendOnly] ON [pay].[PaymentTransactions] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''pay.PaymentTransactions is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([PaymentId]) OR UPDATE([Kind]) OR UPDATE([Gateway]) OR UPDATE([GatewayReference]) OR UPDATE([Status]) OR UPDATE([Amount]) OR UPDATE([PayloadJson]) OR UPDATE([ReceivedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''pay.PaymentTransactions is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [pay].[TR_LedgerEntries_AppendOnly] ON [pay].[LedgerEntries] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''pay.LedgerEntries is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([JournalId]) OR UPDATE([PublicId]) OR UPDATE([AccountId]) OR UPDATE([Debit]) OR UPDATE([Credit]) OR UPDATE([BookingId]) OR UPDATE([PaymentId]) OR UPDATE([RefundId]) OR UPDATE([PayoutId]) OR UPDATE([SettlementId]) OR UPDATE([ReversesEntryId]) OR UPDATE([Description]) OR UPDATE([PostedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''pay.LedgerEntries is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    INSERT INTO [pay].[LedgerAccounts] ([AccountType], [ProviderId])
    SELECT v.[AccountType], NULL FROM (VALUES ('PaymentClearing'), ('CustomerReceivable'), ('PlatformCommission'),
        ('RefundsPayable'), ('PlatformBank'), ('PlatformRefundExpense')) AS v([AccountType])
    WHERE NOT EXISTS (SELECT 1 FROM [pay].[LedgerAccounts] a WHERE a.[AccountType] = v.[AccountType] AND a.[ProviderId] IS NULL);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223090453_Payments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223090453_Payments', N'9.0.15');
END;

COMMIT;
GO

