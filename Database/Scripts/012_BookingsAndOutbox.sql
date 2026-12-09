BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    ALTER TABLE [ops].[ReasonCodes] DROP CONSTRAINT [CK_ReasonCodes_ListCode];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    IF SCHEMA_ID(N'bkg') IS NULL EXEC(N'CREATE SCHEMA [bkg];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    IF SCHEMA_ID(N'com') IS NULL EXEC(N'CREATE SCHEMA [com];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE SEQUENCE [bkg].[BookingNumberSeq] START WITH 10001 INCREMENT BY 1 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE TABLE [bkg].[Bookings] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [BookingNumber] varchar(20) NOT NULL,
        [BookingType] varchar(30) NOT NULL,
        [CustomerUserId] bigint NOT NULL,
        [ProviderId] bigint NOT NULL,
        [ServiceId] int NOT NULL,
        [JobRequestId] bigint NULL,
        [InspectionOfferId] bigint NULL,
        [ParentBookingId] bigint NULL,
        [Status] varchar(30) NOT NULL,
        [AddressId] bigint NOT NULL,
        [WardId] int NOT NULL,
        [AddressText] nvarchar(400) NOT NULL,
        [Latitude] decimal(9,6) NULL,
        [Longitude] decimal(9,6) NULL,
        [SlotStart] datetime2(3) NOT NULL,
        [SlotEnd] datetime2(3) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [Quantity] decimal(10,2) NULL,
        [UnitPrice] decimal(18,2) NULL,
        [EstimatedTotal] decimal(18,2) NULL,
        [VisitFee] decimal(18,2) NULL,
        [InspectionFee] decimal(18,2) NULL,
        [CommissionPercent] decimal(5,2) NOT NULL,
        [ApprovedQuoteVersionId] bigint NULL,
        [FinalAmount] decimal(18,2) NULL,
        [PaymentMethod] varchar(30) NOT NULL,
        [ResponseDueAt] datetime2(3) NULL,
        [AssignDueAt] datetime2(3) NULL,
        [AcceptedAt] datetime2(3) NULL,
        [EnRouteAt] datetime2(3) NULL,
        [ArrivedAt] datetime2(3) NULL,
        [WorkStartedAt] datetime2(3) NULL,
        [WorkSubmittedAt] datetime2(3) NULL,
        [CompletedAt] datetime2(3) NULL,
        [CompletionMethod] varchar(30) NULL,
        [CancelledAt] datetime2(3) NULL,
        [CancelledByUserId] bigint NULL,
        [CancelledByRole] varchar(30) NULL,
        [CancelReasonCodeId] int NULL,
        [CancelNote] nvarchar(500) NULL,
        [CancellationFee] decimal(18,2) NULL,
        [CancelPolicyCode] varchar(50) NULL,
        [CancelCustomerCaused] bit NULL,
        [HasOpenDispute] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Bookings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Bookings_BookingType] CHECK ([BookingType] IN ('FixedPrice', 'Quotation', 'Inspection')),
        CONSTRAINT [CK_Bookings_Cancelled] CHECK ([Status] <> 'Cancelled' OR ([CancelledAt] IS NOT NULL AND [CancelledByRole] IS NOT NULL AND [CancelReasonCodeId] IS NOT NULL)),
        CONSTRAINT [CK_Bookings_CancelledByRole] CHECK ([CancelledByRole] IS NULL OR [CancelledByRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member', 'Support', 'Admin', 'System')),
        CONSTRAINT [CK_Bookings_CompletionMethod] CHECK ([CompletionMethod] IS NULL OR [CompletionMethod] IN ('CustomerApp', 'CustomerCodeViaProvider', 'AdminManual')),
        CONSTRAINT [CK_Bookings_PaymentMethod] CHECK ([PaymentMethod] IN ('Cash', 'Online')),
        CONSTRAINT [CK_Bookings_Pin] CHECK (([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL)),
        CONSTRAINT [CK_Bookings_Slot] CHECK ([SlotStart] < [SlotEnd]),
        CONSTRAINT [CK_Bookings_Status] CHECK ([Status] IN ('Requested', 'Assigned', 'Accepted', 'WorkerEnRoute', 'Arrived', 'Inspection', 'QuotationPending', 'QuotationApproved', 'InProgress', 'WorkSubmitted', 'Completed', 'Disputed', 'Cancelled', 'Refunded')),
        CONSTRAINT [FK_Bookings_Addresses_AddressId] FOREIGN KEY ([AddressId]) REFERENCES [cus].[Addresses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_Bookings_ParentBookingId] FOREIGN KEY ([ParentBookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_ReasonCodes_CancelReasonCodeId] FOREIGN KEY ([CancelReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [cat].[Services] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_Users_CancelledByUserId] FOREIGN KEY ([CancelledByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_Users_CustomerUserId] FOREIGN KEY ([CustomerUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_Wards_WardId] FOREIGN KEY ([WardId]) REFERENCES [geo].[Wards] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE TABLE [com].[OutboxMessages] (
        [Id] bigint NOT NULL IDENTITY,
        [MessageType] varchar(100) NOT NULL,
        [PayloadJson] nvarchar(max) NOT NULL,
        [Channel] varchar(30) NULL,
        [IdempotencyKey] varchar(100) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [Attempts] tinyint NOT NULL,
        [NextAttemptAt] datetime2(3) NOT NULL,
        [LastError] nvarchar(1000) NULL,
        [ProcessedAt] datetime2(3) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_OutboxMessages_Channel] CHECK ([Channel] IS NULL OR [Channel] IN ('Push', 'Sms', 'SignalR', 'Email', 'Internal')),
        CONSTRAINT [CK_OutboxMessages_PayloadJson] CHECK (ISJSON([PayloadJson]) = 1),
        CONSTRAINT [CK_OutboxMessages_Status] CHECK ([Status] IN ('Pending', 'Processing', 'Sent', 'Failed', 'Dead'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE TABLE [bkg].[BookingFiles] (
        [Id] bigint NOT NULL IDENTITY,
        [BookingId] bigint NULL,
        [JobRequestId] bigint NULL,
        [FileId] bigint NOT NULL,
        [Kind] varchar(30) NOT NULL,
        [UploadedByUserId] bigint NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_BookingFiles] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BookingFiles_Kind] CHECK ([Kind] IN ('CustomerIssuePhoto', 'WorkEvidence', 'ExtraWorkPhoto', 'InspectionPhoto')),
        CONSTRAINT [CK_BookingFiles_Owner] CHECK (([BookingId] IS NULL AND [JobRequestId] IS NOT NULL) OR ([BookingId] IS NOT NULL AND [JobRequestId] IS NULL)),
        CONSTRAINT [FK_BookingFiles_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingFiles_Files_FileId] FOREIGN KEY ([FileId]) REFERENCES [fil].[Files] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingFiles_Users_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE TABLE [bkg].[BookingStatusHistory] (
        [Id] bigint NOT NULL IDENTITY,
        [BookingId] bigint NOT NULL,
        [FromStatus] varchar(30) NULL,
        [ToStatus] varchar(30) NOT NULL,
        [Action] varchar(50) NOT NULL,
        [ActorUserId] bigint NULL,
        [ActorRole] varchar(30) NOT NULL,
        [ReasonCodeId] int NULL,
        [Note] nvarchar(500) NULL,
        [OccurredAt] datetime2(3) NOT NULL,
        [CorrelationId] varchar(64) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_BookingStatusHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BookingStatusHistory_ActorRole] CHECK ([ActorRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member', 'Support', 'Admin', 'System')),
        CONSTRAINT [CK_BookingStatusHistory_FromStatus] CHECK ([FromStatus] IS NULL OR [FromStatus] IN ('Requested', 'Assigned', 'Accepted', 'WorkerEnRoute', 'Arrived', 'Inspection', 'QuotationPending', 'QuotationApproved', 'InProgress', 'WorkSubmitted', 'Completed', 'Disputed', 'Cancelled', 'Refunded')),
        CONSTRAINT [CK_BookingStatusHistory_ToStatus] CHECK ([ToStatus] IN ('Requested', 'Assigned', 'Accepted', 'WorkerEnRoute', 'Arrived', 'Inspection', 'QuotationPending', 'QuotationApproved', 'InProgress', 'WorkSubmitted', 'Completed', 'Disputed', 'Cancelled', 'Refunded')),
        CONSTRAINT [FK_BookingStatusHistory_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingStatusHistory_ReasonCodes_ReasonCodeId] FOREIGN KEY ([ReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingStatusHistory_Users_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] ON;
    EXEC(N'INSERT INTO [ops].[ReasonCodes] ([Id], [Code], [CreatedAt], [CreatedByUserId], [IsActive], [IsCustomerCaused], [LabelEn], [LabelNe], [ListCode], [RequiresText], [SortOrder], [UpdatedAt], [UpdatedByUserId])
    VALUES (36, ''provider-no-response'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''The provider did not answer in time'', NULL, ''system-cancel'', CAST(0 AS bit), 1, NULL, NULL),
    (37, ''company-unassigned-at-slot-start'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''No team member was assigned before the start time'', NULL, ''system-cancel'', CAST(0 AS bit), 2, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    EXEC(N'ALTER TABLE [ops].[ReasonCodes] ADD CONSTRAINT [CK_ReasonCodes_ListCode] CHECK ([ListCode] IN (''customer-cancel'', ''provider-reject'', ''provider-cancel'', ''problem-report'', ''contact-support'', ''kyc-decision'', ''restriction'', ''review-hide'', ''refund'', ''admin-cancel'', ''quote-reject'', ''message-report'', ''company-member-unavailable'', ''support-escalation'', ''system-cancel''))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_BookingFiles_BookingId] ON [bkg].[BookingFiles] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_BookingFiles_UploadedByUserId] ON [bkg].[BookingFiles] ([UploadedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE UNIQUE INDEX [UX_BookingFiles_FileId] ON [bkg].[BookingFiles] ([FileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_AddressId] ON [bkg].[Bookings] ([AddressId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_CancelledByUserId] ON [bkg].[Bookings] ([CancelledByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_CancelReasonCodeId] ON [bkg].[Bookings] ([CancelReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_CustomerUserId_CreatedAt] ON [bkg].[Bookings] ([CustomerUserId], [CreatedAt] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_ParentBookingId] ON [bkg].[Bookings] ([ParentBookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_ProviderId_Status_SlotStart] ON [bkg].[Bookings] ([ProviderId], [Status], [SlotStart]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_ServiceId] ON [bkg].[Bookings] ([ServiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Bookings_Status_ResponseDueAt] ON [bkg].[Bookings] ([Status], [ResponseDueAt]) WHERE [Status] = ''Requested''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Bookings_Status_WorkSubmittedAt] ON [bkg].[Bookings] ([Status], [WorkSubmittedAt]) WHERE [Status] = ''WorkSubmitted''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_Bookings_WardId] ON [bkg].[Bookings] ([WardId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Bookings_BookingNumber] ON [bkg].[Bookings] ([BookingNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Bookings_PublicId] ON [bkg].[Bookings] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_BookingStatusHistory_ActorUserId] ON [bkg].[BookingStatusHistory] ([ActorUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_BookingStatusHistory_BookingId_OccurredAt] ON [bkg].[BookingStatusHistory] ([BookingId], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_BookingStatusHistory_ReasonCodeId] ON [bkg].[BookingStatusHistory] ([ReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAt] ON [com].[OutboxMessages] ([Status], [NextAttemptAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    CREATE UNIQUE INDEX [UX_OutboxMessages_IdempotencyKey] ON [com].[OutboxMessages] ([IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [bkg].[TR_BookingStatusHistory_AppendOnly] ON [bkg].[BookingStatusHistory] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''bkg.BookingStatusHistory is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([BookingId]) OR UPDATE([FromStatus]) OR UPDATE([ToStatus]) OR UPDATE([Action]) OR UPDATE([ActorUserId]) OR UPDATE([ActorRole]) OR UPDATE([ReasonCodeId]) OR UPDATE([Note]) OR UPDATE([OccurredAt]) OR UPDATE([CorrelationId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''bkg.BookingStatusHistory is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209050029_BookingsAndOutbox'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209050029_BookingsAndOutbox', N'9.0.15');
END;

COMMIT;
GO

