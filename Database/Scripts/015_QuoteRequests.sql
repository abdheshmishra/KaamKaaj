BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE TABLE [bkg].[JobRequests] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [CustomerUserId] bigint NOT NULL,
        [ServiceId] int NOT NULL,
        [CategoryId] int NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [AddressId] bigint NOT NULL,
        [WardId] int NOT NULL,
        [PreferredFrom] datetime2(3) NULL,
        [PreferredTo] datetime2(3) NULL,
        [PreferredTimeOfDay] varchar(30) NOT NULL,
        [BudgetMin] decimal(18,2) NULL,
        [BudgetMax] decimal(18,2) NULL,
        [Status] varchar(30) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [BookedBookingId] bigint NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_JobRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_JobRequests_Budget] CHECK ([BudgetMin] IS NULL OR [BudgetMax] IS NULL OR [BudgetMin] <= [BudgetMax]),
        CONSTRAINT [CK_JobRequests_PreferredTimeOfDay] CHECK ([PreferredTimeOfDay] IN ('Any', 'Morning', 'Afternoon', 'Evening')),
        CONSTRAINT [CK_JobRequests_Status] CHECK ([Status] IN ('Open', 'QuotesReceived', 'Booked', 'Expired', 'Cancelled')),
        CONSTRAINT [CK_JobRequests_Window] CHECK ([PreferredFrom] IS NULL OR [PreferredTo] IS NULL OR [PreferredFrom] <= [PreferredTo]),
        CONSTRAINT [FK_JobRequests_Addresses_AddressId] FOREIGN KEY ([AddressId]) REFERENCES [cus].[Addresses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobRequests_Bookings_BookedBookingId] FOREIGN KEY ([BookedBookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobRequests_ServiceCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [cat].[ServiceCategories] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobRequests_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [cat].[Services] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobRequests_Users_CustomerUserId] FOREIGN KEY ([CustomerUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobRequests_Wards_WardId] FOREIGN KEY ([WardId]) REFERENCES [geo].[Wards] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE TABLE [bkg].[InspectionOffers] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [JobRequestId] bigint NOT NULL,
        [ProviderId] bigint NOT NULL,
        [Fee] decimal(18,2) NOT NULL,
        [TermsText] nvarchar(1000) NOT NULL,
        [ValidUntil] datetime2(3) NOT NULL,
        [ProposedSlotStart] datetime2(3) NOT NULL,
        [ProposedSlotEnd] datetime2(3) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_InspectionOffers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_InspectionOffers_Fee] CHECK ([Fee] >= 0),
        CONSTRAINT [CK_InspectionOffers_Slot] CHECK ([ProposedSlotStart] < [ProposedSlotEnd]),
        CONSTRAINT [CK_InspectionOffers_Status] CHECK ([Status] IN ('Offered', 'Selected', 'NotSelected', 'Withdrawn', 'Expired')),
        CONSTRAINT [FK_InspectionOffers_JobRequests_JobRequestId] FOREIGN KEY ([JobRequestId]) REFERENCES [bkg].[JobRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_InspectionOffers_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE TABLE [bkg].[JobRequestRecipients] (
        [JobRequestId] bigint NOT NULL,
        [ProviderId] bigint NOT NULL,
        [NotifiedAt] datetime2(3) NOT NULL,
        [Response] varchar(30) NOT NULL,
        [DeclineReasonCodeId] int NULL,
        CONSTRAINT [PK_JobRequestRecipients] PRIMARY KEY ([JobRequestId], [ProviderId]),
        CONSTRAINT [CK_JobRequestRecipients_Response] CHECK ([Response] IN ('Pending', 'Quoted', 'InspectionOffered', 'Declined')),
        CONSTRAINT [FK_JobRequestRecipients_JobRequests_JobRequestId] FOREIGN KEY ([JobRequestId]) REFERENCES [bkg].[JobRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobRequestRecipients_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobRequestRecipients_ReasonCodes_DeclineReasonCodeId] FOREIGN KEY ([DeclineReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE TABLE [bkg].[Quotes] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [JobRequestId] bigint NULL,
        [BookingId] bigint NULL,
        [ProviderId] bigint NOT NULL,
        [Purpose] varchar(30) NOT NULL,
        [CurrentVersionNo] int NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Quotes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Quotes_Owner] CHECK ([JobRequestId] IS NOT NULL OR [BookingId] IS NOT NULL),
        CONSTRAINT [CK_Quotes_Purpose] CHECK ([Purpose] IN ('Initial', 'AfterInspection', 'ExtraWork', 'OnSite')),
        CONSTRAINT [FK_Quotes_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Quotes_JobRequests_JobRequestId] FOREIGN KEY ([JobRequestId]) REFERENCES [bkg].[JobRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Quotes_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE TABLE [bkg].[QuoteVersions] (
        [Id] bigint NOT NULL IDENTITY,
        [QuoteId] bigint NOT NULL,
        [VersionNo] int NOT NULL,
        [Status] varchar(30) NOT NULL,
        [Subtotal] decimal(18,2) NOT NULL,
        [Discount] decimal(18,2) NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        [EstimatedDuration] nvarchar(50) NULL,
        [TermsText] nvarchar(1000) NULL,
        [ProposedSlotStart] datetime2(3) NULL,
        [ProposedSlotEnd] datetime2(3) NULL,
        [ValidUntil] datetime2(3) NOT NULL,
        [SubmittedByUserId] bigint NOT NULL,
        [SubmittedAt] datetime2(3) NOT NULL,
        [DecidedByUserId] bigint NULL,
        [DecidedAt] datetime2(3) NULL,
        [DecisionChannel] varchar(30) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_QuoteVersions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_QuoteVersions_DecisionChannel] CHECK ([DecisionChannel] IS NULL OR [DecisionChannel] IN ('App', 'Web')),
        CONSTRAINT [CK_QuoteVersions_Slot] CHECK ([ProposedSlotStart] IS NULL OR [ProposedSlotEnd] IS NULL OR [ProposedSlotStart] < [ProposedSlotEnd]),
        CONSTRAINT [CK_QuoteVersions_Status] CHECK ([Status] IN ('Submitted', 'Selected', 'NotSelected', 'Approved', 'Rejected', 'Expired', 'Superseded', 'Withdrawn')),
        CONSTRAINT [CK_QuoteVersions_Totals] CHECK ([Total] = [Subtotal] - [Discount] AND [Discount] >= 0 AND [Total] >= 0),
        CONSTRAINT [FK_QuoteVersions_Quotes_QuoteId] FOREIGN KEY ([QuoteId]) REFERENCES [bkg].[Quotes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QuoteVersions_Users_DecidedByUserId] FOREIGN KEY ([DecidedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QuoteVersions_Users_SubmittedByUserId] FOREIGN KEY ([SubmittedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE TABLE [bkg].[QuoteItems] (
        [Id] bigint NOT NULL IDENTITY,
        [QuoteVersionId] bigint NOT NULL,
        [LineNo] smallint NOT NULL,
        [ItemType] varchar(30) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [Quantity] decimal(10,2) NOT NULL,
        [Unit] nvarchar(30) NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [Amount] AS CAST(ROUND([Quantity] * [UnitPrice], 2) AS decimal(18,2)) PERSISTED,
        CONSTRAINT [PK_QuoteItems] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_QuoteItems_ItemType] CHECK ([ItemType] IN ('Labour', 'Materials', 'Travel', 'Other')),
        CONSTRAINT [CK_QuoteItems_Quantity] CHECK ([Quantity] > 0),
        CONSTRAINT [CK_QuoteItems_UnitPrice] CHECK ([UnitPrice] >= 0),
        CONSTRAINT [FK_QuoteItems_QuoteVersions_QuoteVersionId] FOREIGN KEY ([QuoteVersionId]) REFERENCES [bkg].[QuoteVersions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_Bookings_ApprovedQuoteVersionId] ON [bkg].[Bookings] ([ApprovedQuoteVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_Bookings_InspectionOfferId] ON [bkg].[Bookings] ([InspectionOfferId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_Bookings_JobRequestId] ON [bkg].[Bookings] ([JobRequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_BookingFiles_JobRequestId] ON [bkg].[BookingFiles] ([JobRequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_InspectionOffers_ProviderId] ON [bkg].[InspectionOffers] ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_InspectionOffers_JobRequestId_ProviderId_Offered] ON [bkg].[InspectionOffers] ([JobRequestId], [ProviderId]) WHERE [Status] = ''Offered''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE UNIQUE INDEX [UX_InspectionOffers_PublicId] ON [bkg].[InspectionOffers] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequestRecipients_DeclineReasonCodeId] ON [bkg].[JobRequestRecipients] ([DeclineReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequestRecipients_ProviderId_Response] ON [bkg].[JobRequestRecipients] ([ProviderId], [Response]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequests_AddressId] ON [bkg].[JobRequests] ([AddressId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequests_BookedBookingId] ON [bkg].[JobRequests] ([BookedBookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequests_CategoryId] ON [bkg].[JobRequests] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequests_CustomerUserId_CreatedAt] ON [bkg].[JobRequests] ([CustomerUserId], [CreatedAt] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequests_ServiceId] ON [bkg].[JobRequests] ([ServiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequests_Status_ExpiresAt] ON [bkg].[JobRequests] ([Status], [ExpiresAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_JobRequests_WardId] ON [bkg].[JobRequests] ([WardId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE UNIQUE INDEX [UX_JobRequests_PublicId] ON [bkg].[JobRequests] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE UNIQUE INDEX [UX_QuoteItems_QuoteVersionId_LineNo] ON [bkg].[QuoteItems] ([QuoteVersionId], [LineNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_Quotes_BookingId] ON [bkg].[Quotes] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_Quotes_ProviderId] ON [bkg].[Quotes] ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Quotes_JobRequestId_ProviderId] ON [bkg].[Quotes] ([JobRequestId], [ProviderId]) WHERE [JobRequestId] IS NOT NULL AND [BookingId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Quotes_PublicId] ON [bkg].[Quotes] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_QuoteVersions_DecidedByUserId] ON [bkg].[QuoteVersions] ([DecidedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_QuoteVersions_Status_ValidUntil] ON [bkg].[QuoteVersions] ([Status], [ValidUntil]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE INDEX [IX_QuoteVersions_SubmittedByUserId] ON [bkg].[QuoteVersions] ([SubmittedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    CREATE UNIQUE INDEX [UX_QuoteVersions_QuoteId_VersionNo] ON [bkg].[QuoteVersions] ([QuoteId], [VersionNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    ALTER TABLE [bkg].[BookingFiles] ADD CONSTRAINT [FK_BookingFiles_JobRequests_JobRequestId] FOREIGN KEY ([JobRequestId]) REFERENCES [bkg].[JobRequests] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    ALTER TABLE [bkg].[Bookings] ADD CONSTRAINT [FK_Bookings_InspectionOffers_InspectionOfferId] FOREIGN KEY ([InspectionOfferId]) REFERENCES [bkg].[InspectionOffers] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    ALTER TABLE [bkg].[Bookings] ADD CONSTRAINT [FK_Bookings_JobRequests_JobRequestId] FOREIGN KEY ([JobRequestId]) REFERENCES [bkg].[JobRequests] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    ALTER TABLE [bkg].[Bookings] ADD CONSTRAINT [FK_Bookings_QuoteVersions_ApprovedQuoteVersionId] FOREIGN KEY ([ApprovedQuoteVersionId]) REFERENCES [bkg].[QuoteVersions] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [bkg].[TR_QuoteVersions_AppendOnly] ON [bkg].[QuoteVersions] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''bkg.QuoteVersions is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([QuoteId]) OR UPDATE([VersionNo]) OR UPDATE([Subtotal]) OR UPDATE([Discount]) OR UPDATE([Total]) OR UPDATE([EstimatedDuration]) OR UPDATE([TermsText]) OR UPDATE([ProposedSlotStart]) OR UPDATE([ProposedSlotEnd]) OR UPDATE([ValidUntil]) OR UPDATE([SubmittedByUserId]) OR UPDATE([SubmittedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''bkg.QuoteVersions is append-only: only Status, DecidedByUserId, DecidedAt, DecisionChannel can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [bkg].[TR_QuoteItems_AppendOnly] ON [bkg].[QuoteItems] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''bkg.QuoteItems is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([QuoteVersionId]) OR UPDATE([LineNo]) OR UPDATE([ItemType]) OR UPDATE([Description]) OR UPDATE([Quantity]) OR UPDATE([Unit]) OR UPDATE([UnitPrice])
            THROW 51001, ''bkg.QuoteItems is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209064900_QuoteRequests'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209064900_QuoteRequests', N'9.0.15');
END;

COMMIT;
GO

