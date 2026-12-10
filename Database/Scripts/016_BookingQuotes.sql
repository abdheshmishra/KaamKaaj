BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    ALTER TABLE [bkg].[Bookings] ADD [NewPriceDueAt] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    CREATE TABLE [bkg].[ExtraWorkFlags] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [BookingId] bigint NOT NULL,
        [FlaggedByUserId] bigint NOT NULL,
        [Note] nvarchar(1000) NOT NULL,
        [ResolvedQuoteVersionId] bigint NULL,
        [ResolvedAt] datetime2(3) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_ExtraWorkFlags] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ExtraWorkFlags_Resolved] CHECK (([ResolvedQuoteVersionId] IS NULL AND [ResolvedAt] IS NULL) OR ([ResolvedQuoteVersionId] IS NOT NULL AND [ResolvedAt] IS NOT NULL)),
        CONSTRAINT [FK_ExtraWorkFlags_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ExtraWorkFlags_QuoteVersions_ResolvedQuoteVersionId] FOREIGN KEY ([ResolvedQuoteVersionId]) REFERENCES [bkg].[QuoteVersions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ExtraWorkFlags_Users_FlaggedByUserId] FOREIGN KEY ([FlaggedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] ON;
    EXEC(N'INSERT INTO [ops].[ReasonCodes] ([Id], [Code], [CreatedAt], [CreatedByUserId], [IsActive], [IsCustomerCaused], [LabelEn], [LabelNe], [ListCode], [RequiresText], [SortOrder], [UpdatedAt], [UpdatedByUserId])
    VALUES (38, ''customer-ended-after-price'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''The customer ended the job instead of accepting the price'', NULL, ''system-cancel'', CAST(0 AS bit), 3, NULL, NULL),
    (39, ''no-new-price'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''The provider did not send a new price in time'', NULL, ''system-cancel'', CAST(0 AS bit), 4, NULL, NULL),
    (40, ''third-price-rejected'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''The customer turned down a third price'', NULL, ''system-cancel'', CAST(0 AS bit), 5, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Bookings_NewPriceDueAt] ON [bkg].[Bookings] ([NewPriceDueAt]) WHERE [NewPriceDueAt] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    CREATE INDEX [IX_ExtraWorkFlags_BookingId] ON [bkg].[ExtraWorkFlags] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    CREATE INDEX [IX_ExtraWorkFlags_FlaggedByUserId] ON [bkg].[ExtraWorkFlags] ([FlaggedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    CREATE INDEX [IX_ExtraWorkFlags_ResolvedQuoteVersionId] ON [bkg].[ExtraWorkFlags] ([ResolvedQuoteVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ExtraWorkFlags_PublicId] ON [bkg].[ExtraWorkFlags] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043100_BookingQuotes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210043100_BookingQuotes', N'9.0.15');
END;

COMMIT;
GO

