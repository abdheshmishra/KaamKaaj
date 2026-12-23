BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE TABLE [com].[Conversations] (
        [Id] bigint NOT NULL IDENTITY,
        [BookingId] bigint NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_Conversations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Conversations_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE TABLE [com].[Messages] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [ConversationId] bigint NOT NULL,
        [SenderUserId] bigint NOT NULL,
        [Body] nvarchar(2000) NULL,
        [FileId] bigint NULL,
        [ClientMessageId] uniqueidentifier NOT NULL,
        [ReportedAt] datetime2(3) NULL,
        [ReportedByUserId] bigint NULL,
        [ReportReasonCodeId] int NULL,
        [ReportNote] nvarchar(500) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_Messages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Messages_Content] CHECK ([Body] IS NOT NULL OR [FileId] IS NOT NULL),
        CONSTRAINT [CK_Messages_Report] CHECK (([ReportedAt] IS NULL AND [ReportedByUserId] IS NULL AND [ReportReasonCodeId] IS NULL) OR ([ReportedAt] IS NOT NULL AND [ReportedByUserId] IS NOT NULL AND [ReportReasonCodeId] IS NOT NULL)),
        CONSTRAINT [FK_Messages_Conversations_ConversationId] FOREIGN KEY ([ConversationId]) REFERENCES [com].[Conversations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Messages_Files_FileId] FOREIGN KEY ([FileId]) REFERENCES [fil].[Files] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Messages_ReasonCodes_ReportReasonCodeId] FOREIGN KEY ([ReportReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Messages_Users_ReportedByUserId] FOREIGN KEY ([ReportedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Messages_Users_SenderUserId] FOREIGN KEY ([SenderUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE TABLE [com].[ConversationMembers] (
        [ConversationId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [MemberRole] varchar(30) NOT NULL,
        [LastReadMessageId] bigint NULL,
        CONSTRAINT [PK_ConversationMembers] PRIMARY KEY ([ConversationId], [UserId]),
        CONSTRAINT [CK_ConversationMembers_MemberRole] CHECK ([MemberRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member')),
        CONSTRAINT [FK_ConversationMembers_Conversations_ConversationId] FOREIGN KEY ([ConversationId]) REFERENCES [com].[Conversations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ConversationMembers_Messages_LastReadMessageId] FOREIGN KEY ([LastReadMessageId]) REFERENCES [com].[Messages] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ConversationMembers_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] ON;
    EXEC(N'INSERT INTO [ops].[ReasonCodes] ([Id], [Code], [CreatedAt], [CreatedByUserId], [IsActive], [IsCustomerCaused], [LabelEn], [LabelNe], [ListCode], [RequiresText], [SortOrder], [UpdatedAt], [UpdatedByUserId])
    VALUES (41, ''off-platform-payment'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Asks to pay outside the app'', NULL, ''message-report'', CAST(0 AS bit), 1, NULL, NULL),
    (42, ''abusive-or-rude'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Abusive or rude'', NULL, ''message-report'', CAST(0 AS bit), 2, NULL, NULL),
    (43, ''harassment'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Harassment or threats'', NULL, ''message-report'', CAST(0 AS bit), 3, NULL, NULL),
    (44, ''spam-or-scam'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Spam or scam'', NULL, ''message-report'', CAST(0 AS bit), 4, NULL, NULL),
    (45, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''message-report'', CAST(1 AS bit), 5, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE INDEX [IX_ConversationMembers_LastReadMessageId] ON [com].[ConversationMembers] ([LastReadMessageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE INDEX [IX_ConversationMembers_UserId] ON [com].[ConversationMembers] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Conversations_BookingId] ON [com].[Conversations] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE INDEX [IX_Messages_ConversationId_Id] ON [com].[Messages] ([ConversationId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE INDEX [IX_Messages_ReportedByUserId] ON [com].[Messages] ([ReportedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE INDEX [IX_Messages_ReportReasonCodeId] ON [com].[Messages] ([ReportReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Messages_FileId] ON [com].[Messages] ([FileId]) WHERE [FileId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Messages_PublicId] ON [com].[Messages] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Messages_SenderUserId_ClientMessageId] ON [com].[Messages] ([SenderUserId], [ClientMessageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [com].[TR_Messages_AppendOnly] ON [com].[Messages] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''com.Messages is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([PublicId]) OR UPDATE([ConversationId]) OR UPDATE([SenderUserId]) OR UPDATE([Body]) OR UPDATE([FileId]) OR UPDATE([ClientMessageId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''com.Messages is append-only: only ReportedAt, ReportedByUserId, ReportReasonCodeId, ReportNote can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223045942_Chat'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223045942_Chat', N'9.0.15');
END;

COMMIT;
GO

