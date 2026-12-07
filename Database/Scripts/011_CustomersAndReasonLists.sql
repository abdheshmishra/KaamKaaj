BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    IF SCHEMA_ID(N'cus') IS NULL EXEC(N'CREATE SCHEMA [cus];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    DECLARE @var sysname;
    SELECT @var = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ops].[AuditLogs]') AND [c].[name] = N'ReasonCodeId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [ops].[AuditLogs] DROP CONSTRAINT [' + @var + '];');
    ALTER TABLE [ops].[AuditLogs] ALTER COLUMN [ReasonCodeId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE TABLE [cus].[Addresses] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [UserId] bigint NOT NULL,
        [Label] nvarchar(50) NOT NULL,
        [WardId] int NOT NULL,
        [StreetLandmark] nvarchar(300) NOT NULL,
        [Latitude] decimal(9,6) NULL,
        [Longitude] decimal(9,6) NULL,
        [IsDefault] bit NOT NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Addresses] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Addresses_Pin] CHECK (([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL)),
        CONSTRAINT [FK_Addresses_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Addresses_Wards_WardId] FOREIGN KEY ([WardId]) REFERENCES [geo].[Wards] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE TABLE [cus].[CustomerProfiles] (
        [UserId] bigint NOT NULL,
        [ProfilePhotoFileId] bigint NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_CustomerProfiles] PRIMARY KEY ([UserId]),
        CONSTRAINT [FK_CustomerProfiles_Files_ProfilePhotoFileId] FOREIGN KEY ([ProfilePhotoFileId]) REFERENCES [fil].[Files] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerProfiles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE TABLE [ops].[ReasonCodes] (
        [Id] int NOT NULL IDENTITY,
        [ListCode] varchar(50) NOT NULL,
        [Code] varchar(50) NOT NULL,
        [LabelEn] nvarchar(150) NOT NULL,
        [LabelNe] nvarchar(150) NULL,
        [RequiresText] bit NOT NULL,
        [IsCustomerCaused] bit NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [SortOrder] int NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_ReasonCodes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ReasonCodes_ListCode] CHECK ([ListCode] IN ('customer-cancel', 'provider-reject', 'provider-cancel', 'problem-report', 'contact-support', 'kyc-decision', 'restriction', 'review-hide', 'refund', 'admin-cancel', 'quote-reject', 'message-report', 'company-member-unavailable', 'support-escalation'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] ON;
    EXEC(N'INSERT INTO [ops].[ReasonCodes] ([Id], [Code], [CreatedAt], [CreatedByUserId], [IsActive], [IsCustomerCaused], [LabelEn], [LabelNe], [ListCode], [RequiresText], [SortOrder], [UpdatedAt], [UpdatedByUserId])
    VALUES (1, ''changed-my-mind'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Changed my mind'', NULL, ''customer-cancel'', CAST(0 AS bit), 1, NULL, NULL),
    (2, ''found-someone-else'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Found someone else'', NULL, ''customer-cancel'', CAST(0 AS bit), 2, NULL, NULL),
    (3, ''booked-by-mistake'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Booked by mistake'', NULL, ''customer-cancel'', CAST(0 AS bit), 3, NULL, NULL),
    (4, ''wrong-time-or-date'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Wrong time/date'', NULL, ''customer-cancel'', CAST(0 AS bit), 4, NULL, NULL),
    (5, ''provider-asked-to-cancel'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Provider asked me to cancel'', NULL, ''customer-cancel'', CAST(0 AS bit), 5, NULL, NULL),
    (6, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''customer-cancel'', CAST(1 AS bit), 6, NULL, NULL),
    (7, ''not-available'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Not available at that time'', NULL, ''provider-reject'', CAST(0 AS bit), 1, NULL, NULL),
    (8, ''outside-service-area'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Outside my service area'', NULL, ''provider-reject'', CAST(0 AS bit), 2, NULL, NULL),
    (9, ''not-in-my-skills'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Job not in my skills'', NULL, ''provider-reject'', CAST(0 AS bit), 3, NULL, NULL),
    (10, ''price-not-suitable'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Price not suitable'', NULL, ''provider-reject'', CAST(0 AS bit), 4, NULL, NULL),
    (11, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''provider-reject'', CAST(1 AS bit), 5, NULL, NULL),
    (12, ''emergency-or-illness'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Emergency/illness'', NULL, ''provider-cancel'', CAST(0 AS bit), 1, NULL, NULL),
    (13, ''transport-problem'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Transport problem'', NULL, ''provider-cancel'', CAST(0 AS bit), 2, NULL, NULL),
    (14, ''customer-unreachable'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Customer unreachable'', NULL, ''provider-cancel'', CAST(0 AS bit), 3, NULL, NULL),
    (15, ''unsafe-location'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Unsafe location'', NULL, ''provider-cancel'', CAST(0 AS bit), 4, NULL, NULL),
    (16, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''provider-cancel'', CAST(1 AS bit), 5, NULL, NULL),
    (17, ''work-not-completed'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Work not completed'', NULL, ''problem-report'', CAST(0 AS bit), 1, NULL, NULL),
    (18, ''poor-quality'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Poor quality'', NULL, ''problem-report'', CAST(0 AS bit), 2, NULL, NULL),
    (19, ''charged-more-than-agreed'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Charged more than agreed'', NULL, ''problem-report'', CAST(0 AS bit), 3, NULL, NULL),
    (20, ''no-show'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''No-show'', NULL, ''problem-report'', CAST(0 AS bit), 4, NULL, NULL),
    (21, ''damage-to-property'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Damage to property'', NULL, ''problem-report'', CAST(0 AS bit), 5, NULL, NULL),
    (22, ''rude-or-unsafe'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Rude or unsafe behaviour'', NULL, ''problem-report'', CAST(0 AS bit), 6, NULL, NULL),
    (23, ''payment-issue'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Payment issue'', NULL, ''problem-report'', CAST(0 AS bit), 7, NULL, NULL),
    (24, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''problem-report'', CAST(1 AS bit), 8, NULL, NULL),
    (25, ''account-or-login'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Account or login'', NULL, ''contact-support'', CAST(0 AS bit), 1, NULL, NULL),
    (26, ''verification'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Verification'', NULL, ''contact-support'', CAST(0 AS bit), 2, NULL, NULL),
    (27, ''payments-or-payouts'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Payments/payouts'', NULL, ''contact-support'', CAST(0 AS bit), 3, NULL, NULL),
    (28, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''contact-support'', CAST(1 AS bit), 4, NULL, NULL),
    (29, ''document-unclear'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Document unclear'', NULL, ''kyc-decision'', CAST(0 AS bit), 1, NULL, NULL),
    (30, ''document-expired'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Document expired'', NULL, ''kyc-decision'', CAST(0 AS bit), 2, NULL, NULL),
    (31, ''details-do-not-match'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Name/details don''''t match'', NULL, ''kyc-decision'', CAST(0 AS bit), 3, NULL, NULL),
    (32, ''selfie-does-not-match'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Selfie doesn''''t match ID'', NULL, ''kyc-decision'', CAST(0 AS bit), 4, NULL, NULL),
    (33, ''under-18'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Under 18'', NULL, ''kyc-decision'', CAST(0 AS bit), 5, NULL, NULL),
    (34, ''duplicate-account'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Duplicate account'', NULL, ''kyc-decision'', CAST(0 AS bit), 6, NULL, NULL),
    (35, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''kyc-decision'', CAST(1 AS bit), 7, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE INDEX [IX_ProviderApplications_DecisionReasonCodeId] ON [prv].[ProviderApplications] ([DecisionReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_ReasonCodeId] ON [ops].[AuditLogs] ([ReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE INDEX [IX_Addresses_UserId_IsDeleted] ON [cus].[Addresses] ([UserId], [IsDeleted]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE INDEX [IX_Addresses_WardId] ON [cus].[Addresses] ([WardId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Addresses_PublicId] ON [cus].[Addresses] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Addresses_UserId_Default] ON [cus].[Addresses] ([UserId]) WHERE [IsDefault] = 1 AND [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE INDEX [IX_CustomerProfiles_ProfilePhotoFileId] ON [cus].[CustomerProfiles] ([ProfilePhotoFileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ReasonCodes_ListCode_Code] ON [ops].[ReasonCodes] ([ListCode], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    ALTER TABLE [ops].[AuditLogs] ADD CONSTRAINT [FK_AuditLogs_ReasonCodes_ReasonCodeId] FOREIGN KEY ([ReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    ALTER TABLE [prv].[ProviderApplications] ADD CONSTRAINT [FK_ProviderApplications_ReasonCodes_DecisionReasonCodeId] FOREIGN KEY ([DecisionReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    INSERT INTO [cus].[CustomerProfiles] ([UserId])
    SELECT u.[Id]
    FROM [idn].[Users] u
    WHERE EXISTS (SELECT 1 FROM [idn].[UserRoles] r WHERE r.[UserId] = u.[Id] AND r.[RoleId] = 1)
      AND NOT EXISTS (SELECT 1 FROM [cus].[CustomerProfiles] p WHERE p.[UserId] = u.[Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207055706_CustomersAndReasonLists'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207055706_CustomersAndReasonLists', N'9.0.15');
END;

COMMIT;
GO

