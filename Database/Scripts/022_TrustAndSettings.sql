BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE TABLE [trs].[AccountRestrictions] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [UserId] bigint NOT NULL,
        [Level] varchar(30) NOT NULL,
        [ReasonCodeId] int NOT NULL,
        [Note] nvarchar(1000) NOT NULL,
        [StartsAt] datetime2(3) NOT NULL,
        [EndsAt] datetime2(3) NULL,
        [LiftedAt] datetime2(3) NULL,
        [LiftedByUserId] bigint NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_AccountRestrictions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AccountRestrictions_Level] CHECK ([Level] IN ('Restricted', 'Suspended')),
        CONSTRAINT [CK_AccountRestrictions_Lifted] CHECK (([LiftedAt] IS NULL AND [LiftedByUserId] IS NULL) OR [LiftedAt] IS NOT NULL),
        CONSTRAINT [FK_AccountRestrictions_ReasonCodes_ReasonCodeId] FOREIGN KEY ([ReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AccountRestrictions_Users_LiftedByUserId] FOREIGN KEY ([LiftedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AccountRestrictions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE TABLE [trs].[CaseRecommendations] (
        [Id] bigint NOT NULL IDENTITY,
        [CaseId] bigint NOT NULL,
        [AgentUserId] bigint NOT NULL,
        [RecommendedOutcomesJson] nvarchar(1000) NOT NULL,
        [Note] nvarchar(1000) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_CaseRecommendations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CaseRecommendations_RecommendedOutcomesJson] CHECK (ISJSON([RecommendedOutcomesJson]) = 1),
        CONSTRAINT [FK_CaseRecommendations_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [trs].[Cases] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CaseRecommendations_Users_AgentUserId] FOREIGN KEY ([AgentUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE TABLE [trs].[DisputeResolutions] (
        [Id] bigint NOT NULL IDENTITY,
        [CaseId] bigint NOT NULL,
        [ResolvedByUserId] bigint NOT NULL,
        [ResolvedAt] datetime2(3) NOT NULL,
        [ReasonNote] nvarchar(2000) NOT NULL,
        [FinalBookingStatus] varchar(30) NOT NULL,
        [FollowUpBookingId] bigint NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_DisputeResolutions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DisputeResolutions_FinalBookingStatus] CHECK ([FinalBookingStatus] IN ('Completed', 'Refunded', 'Cancelled')),
        CONSTRAINT [FK_DisputeResolutions_Bookings_FollowUpBookingId] FOREIGN KEY ([FollowUpBookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DisputeResolutions_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [trs].[Cases] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DisputeResolutions_Users_ResolvedByUserId] FOREIGN KEY ([ResolvedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE TABLE [trs].[FraudFlags] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [SubjectUserId] bigint NULL,
        [ProviderId] bigint NULL,
        [BookingId] bigint NULL,
        [FlagType] varchar(50) NOT NULL,
        [Source] varchar(30) NOT NULL,
        [Severity] varchar(30) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [Note] nvarchar(1000) NULL,
        [ResolvedByUserId] bigint NULL,
        [ResolvedAt] datetime2(3) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_FraudFlags] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_FraudFlags_Severity] CHECK ([Severity] IN ('Low', 'Medium', 'High')),
        CONSTRAINT [CK_FraudFlags_Source] CHECK ([Source] IN ('Rule', 'Admin')),
        CONSTRAINT [CK_FraudFlags_Status] CHECK ([Status] IN ('Open', 'Dismissed', 'Actioned')),
        CONSTRAINT [CK_FraudFlags_Subject] CHECK ([SubjectUserId] IS NOT NULL OR [ProviderId] IS NOT NULL OR [BookingId] IS NOT NULL),
        CONSTRAINT [FK_FraudFlags_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_FraudFlags_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_FraudFlags_Users_ResolvedByUserId] FOREIGN KEY ([ResolvedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_FraudFlags_Users_SubjectUserId] FOREIGN KEY ([SubjectUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE TABLE [ops].[ProductEvents] (
        [Id] bigint NOT NULL IDENTITY,
        [EventType] varchar(50) NOT NULL,
        [UserId] bigint NULL,
        [AnonymousId] uniqueidentifier NULL,
        [SessionPublicId] uniqueidentifier NULL,
        [OccurredAt] datetime2(3) NOT NULL,
        [PropsJson] nvarchar(2000) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_ProductEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProductEvents_EventType] CHECK ([EventType] IN ('search', 'provider-viewed', 'booking-started', 'booking-submitted', 'quote-request-started', 'quote-request-submitted')),
        CONSTRAINT [CK_ProductEvents_PropsJson] CHECK ([PropsJson] IS NULL OR ISJSON([PropsJson]) = 1)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE TABLE [ops].[SystemSettings] (
        [Key] varchar(100) NOT NULL,
        [Value] nvarchar(400) NOT NULL,
        [ValueType] varchar(20) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [ValidFromUtc] datetime2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
        [ValidToUtc] datetime2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_SystemSettings] PRIMARY KEY ([Key]),
        CONSTRAINT [CK_SystemSettings_ValueType] CHECK ([ValueType] IN ('int', 'decimal', 'bool', 'string')),
        PERIOD FOR SYSTEM_TIME([ValidFromUtc], [ValidToUtc])
    ) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [ops].[SystemSettingsHistory]));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE TABLE [trs].[DisputeOutcomes] (
        [Id] bigint NOT NULL IDENTITY,
        [ResolutionId] bigint NOT NULL,
        [Outcome] varchar(30) NOT NULL,
        [FaultParty] varchar(30) NULL,
        [Amount] decimal(18,2) NULL,
        [RefundId] bigint NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_DisputeOutcomes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DisputeOutcomes_Amount] CHECK ([Amount] IS NULL OR [Amount] > 0),
        CONSTRAINT [CK_DisputeOutcomes_FaultParty] CHECK ([FaultParty] IS NULL OR [FaultParty] IN ('Provider', 'Platform')),
        CONSTRAINT [CK_DisputeOutcomes_Outcome] CHECK ([Outcome] IN ('NoAction', 'PriceReduction', 'PartialRefund', 'FullRefund', 'Rework', 'ProviderPenalty', 'CustomerPenalty')),
        CONSTRAINT [FK_DisputeOutcomes_DisputeResolutions_ResolutionId] FOREIGN KEY ([ResolutionId]) REFERENCES [trs].[DisputeResolutions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DisputeOutcomes_Refunds_RefundId] FOREIGN KEY ([RefundId]) REFERENCES [pay].[Refunds] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] ON;
    EXEC(N'INSERT INTO [ops].[ReasonCodes] ([Id], [Code], [CreatedAt], [CreatedByUserId], [IsActive], [IsCustomerCaused], [LabelEn], [LabelNe], [ListCode], [RequiresText], [SortOrder], [UpdatedAt], [UpdatedByUserId])
    VALUES (46, ''cash-mismatch-pattern'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Repeated cash mismatches'', NULL, ''restriction'', CAST(0 AS bit), 1, NULL, NULL),
    (47, ''safety-concern'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Safety concern'', NULL, ''restriction'', CAST(0 AS bit), 2, NULL, NULL),
    (48, ''policy-breach'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Breach of platform rules'', NULL, ''restriction'', CAST(0 AS bit), 3, NULL, NULL),
    (49, ''fraud-suspected'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Suspected fraud'', NULL, ''restriction'', CAST(0 AS bit), 4, NULL, NULL),
    (50, ''abusive-behaviour'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Abusive behaviour'', NULL, ''restriction'', CAST(0 AS bit), 5, NULL, NULL),
    (51, ''repeated-no-shows'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Repeated no-shows'', NULL, ''restriction'', CAST(0 AS bit), 6, NULL, NULL),
    (52, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''restriction'', CAST(1 AS bit), 7, NULL, NULL),
    (53, ''customer-not-reachable'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Customer not reachable'', NULL, ''admin-cancel'', CAST(0 AS bit), 1, NULL, NULL),
    (54, ''provider-not-reachable'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Provider not reachable'', NULL, ''admin-cancel'', CAST(0 AS bit), 2, NULL, NULL),
    (55, ''provider-suspended-safety'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Provider suspended for safety'', NULL, ''admin-cancel'', CAST(0 AS bit), 3, NULL, NULL),
    (56, ''customer-suspended-safety'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Customer suspended for safety'', NULL, ''admin-cancel'', CAST(0 AS bit), 4, NULL, NULL),
    (57, ''duplicate-booking'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Duplicate booking'', NULL, ''admin-cancel'', CAST(0 AS bit), 5, NULL, NULL),
    (58, ''asked-by-customer'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Customer asked support to cancel'', NULL, ''admin-cancel'', CAST(0 AS bit), 6, NULL, NULL),
    (59, ''asked-by-provider'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Provider asked support to cancel'', NULL, ''admin-cancel'', CAST(0 AS bit), 7, NULL, NULL),
    (60, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''admin-cancel'', CAST(1 AS bit), 8, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_AccountRestrictions_LiftedByUserId] ON [trs].[AccountRestrictions] ([LiftedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_AccountRestrictions_ReasonCodeId] ON [trs].[AccountRestrictions] ([ReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_AccountRestrictions_UserId_StartsAt] ON [trs].[AccountRestrictions] ([UserId], [StartsAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AccountRestrictions_PublicId] ON [trs].[AccountRestrictions] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_AccountRestrictions_UserId_Current] ON [trs].[AccountRestrictions] ([UserId]) WHERE [LiftedAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_CaseRecommendations_AgentUserId] ON [trs].[CaseRecommendations] ([AgentUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_CaseRecommendations_CaseId] ON [trs].[CaseRecommendations] ([CaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_DisputeOutcomes_RefundId] ON [trs].[DisputeOutcomes] ([RefundId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE UNIQUE INDEX [UX_DisputeOutcomes_ResolutionId_Outcome] ON [trs].[DisputeOutcomes] ([ResolutionId], [Outcome]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_DisputeResolutions_FollowUpBookingId] ON [trs].[DisputeResolutions] ([FollowUpBookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_DisputeResolutions_ResolvedByUserId] ON [trs].[DisputeResolutions] ([ResolvedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE UNIQUE INDEX [UX_DisputeResolutions_CaseId] ON [trs].[DisputeResolutions] ([CaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_FraudFlags_BookingId] ON [trs].[FraudFlags] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_FraudFlags_ProviderId] ON [trs].[FraudFlags] ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_FraudFlags_ResolvedByUserId] ON [trs].[FraudFlags] ([ResolvedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_FraudFlags_Status_CreatedAt] ON [trs].[FraudFlags] ([Status], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_FraudFlags_SubjectUserId] ON [trs].[FraudFlags] ([SubjectUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE UNIQUE INDEX [UX_FraudFlags_PublicId] ON [trs].[FraudFlags] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    CREATE INDEX [IX_ProductEvents_EventType_OccurredAt] ON [ops].[ProductEvents] ([EventType], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [trs].[TR_CaseRecommendations_AppendOnly] ON [trs].[CaseRecommendations] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''trs.CaseRecommendations is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([CaseId]) OR UPDATE([AgentUserId]) OR UPDATE([RecommendedOutcomesJson]) OR UPDATE([Note]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''trs.CaseRecommendations is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [ops].[TR_ProductEvents_AppendOnly] ON [ops].[ProductEvents] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''ops.ProductEvents is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([EventType]) OR UPDATE([UserId]) OR UPDATE([AnonymousId]) OR UPDATE([SessionPublicId]) OR UPDATE([OccurredAt]) OR UPDATE([PropsJson]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''ops.ProductEvents is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223172832_TrustAndSettings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223172832_TrustAndSettings', N'9.0.15');
END;

COMMIT;
GO

