BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    IF SCHEMA_ID(N'cat') IS NULL EXEC(N'CREATE SCHEMA [cat];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    IF SCHEMA_ID(N'fil') IS NULL EXEC(N'CREATE SCHEMA [fil];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE TABLE [fil].[Files] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [StorageKey] nvarchar(400) NOT NULL,
        [OriginalFileName] nvarchar(255) NULL,
        [ContentType] varchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [Sha256] varbinary(32) NOT NULL,
        [Purpose] varchar(30) NOT NULL,
        [Sensitivity] varchar(30) NOT NULL,
        [UploadedByUserId] bigint NOT NULL,
        [ScanStatus] varchar(30) NOT NULL,
        [RetentionUntilUtc] datetime2(3) NULL,
        [DeletedAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Files] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Files_Purpose] CHECK ([Purpose] IN ('KycDocument', 'BookingPhoto', 'WorkEvidence', 'ChatPhoto', 'CaseEvidence', 'CategoryIcon', 'ProfilePhoto')),
        CONSTRAINT [CK_Files_ScanStatus] CHECK ([ScanStatus] IN ('Pending', 'Clean', 'Rejected')),
        CONSTRAINT [CK_Files_Sensitivity] CHECK ([Sensitivity] IN ('Public', 'Private', 'Restricted')),
        CONSTRAINT [FK_Files_Users_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE TABLE [cat].[ServiceCategories] (
        [Id] int NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [NameNe] nvarchar(100) NULL,
        [DescriptionEn] nvarchar(500) NULL,
        [DescriptionNe] nvarchar(500) NULL,
        [IconFileId] bigint NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [ValidFromUtc] datetime2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
        [ValidToUtc] datetime2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_ServiceCategories] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ServiceCategories_NameNe] CHECK ([IsActive] = 0 OR [NameNe] IS NOT NULL),
        CONSTRAINT [FK_ServiceCategories_Files_IconFileId] FOREIGN KEY ([IconFileId]) REFERENCES [fil].[Files] ([Id]) ON DELETE NO ACTION,
        PERIOD FOR SYSTEM_TIME([ValidFromUtc], [ValidToUtc])
    ) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [cat].[ServiceCategoriesHistory]));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE TABLE [cat].[CommissionRules] (
        [Id] int NOT NULL IDENTITY,
        [CategoryId] int NOT NULL,
        [CommissionPercent] decimal(5,2) NOT NULL,
        [EffectiveFromUtc] datetime2(3) NOT NULL,
        [EffectiveToUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_CommissionRules] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CommissionRules_CommissionPercent] CHECK ([CommissionPercent] >= 0 AND [CommissionPercent] <= 100),
        CONSTRAINT [FK_CommissionRules_ServiceCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [cat].[ServiceCategories] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE TABLE [cat].[Services] (
        [Id] int NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [CategoryId] int NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [NameNe] nvarchar(100) NULL,
        [DescriptionEn] nvarchar(500) NULL,
        [DescriptionNe] nvarchar(500) NULL,
        [BookingMode] varchar(30) NOT NULL,
        [PriceBasis] varchar(30) NULL,
        [UnitNameEn] nvarchar(30) NULL,
        [UnitNameNe] nvarchar(30) NULL,
        [MinHours] decimal(5,2) NULL,
        [MinPrice] decimal(18,2) NULL,
        [MaxPrice] decimal(18,2) NULL,
        [VisitFee] decimal(18,2) NULL,
        [InspectionFee] decimal(18,2) NULL,
        [FeeDisclosureEn] nvarchar(500) NULL,
        [FeeDisclosureNe] nvarchar(500) NULL,
        [WhatsIncludedEn] nvarchar(1000) NULL,
        [WhatsIncludedNe] nvarchar(1000) NULL,
        [DefaultDurationMinutes] smallint NOT NULL DEFAULT CAST(120 AS smallint),
        [MaxQuantity] smallint NOT NULL DEFAULT CAST(20 AS smallint),
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [ValidFromUtc] datetime2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
        [ValidToUtc] datetime2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Services] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Services_ActiveNeedsRange] CHECK ([IsActive] = 0 OR [BookingMode] = 'Quotation' OR ([PriceBasis] IS NOT NULL AND [MinPrice] IS NOT NULL AND [MaxPrice] IS NOT NULL)),
        CONSTRAINT [CK_Services_BookingMode] CHECK ([BookingMode] IN ('FixedPrice', 'Quotation', 'Both')),
        CONSTRAINT [CK_Services_NameNe] CHECK ([IsActive] = 0 OR [NameNe] IS NOT NULL),
        CONSTRAINT [CK_Services_PriceBasis] CHECK ([PriceBasis] IS NULL OR [PriceBasis] IN ('Fixed', 'PerUnit', 'PerHour', 'StartingFrom')),
        CONSTRAINT [CK_Services_PriceRange] CHECK ([MinPrice] IS NULL OR [MaxPrice] IS NULL OR [MinPrice] <= [MaxPrice]),
        CONSTRAINT [FK_Services_ServiceCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [cat].[ServiceCategories] ([Id]) ON DELETE NO ACTION,
        PERIOD FOR SYSTEM_TIME([ValidFromUtc], [ValidToUtc])
    ) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [cat].[ServicesHistory]));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAtUtc', N'CreatedByUserId', N'DescriptionEn', N'DescriptionNe', N'IconFileId', N'IsActive', N'NameEn', N'NameNe', N'PublicId', N'SortOrder', N'UpdatedAtUtc', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[cat].[ServiceCategories]'))
        SET IDENTITY_INSERT [cat].[ServiceCategories] ON;
    EXEC(N'INSERT INTO [cat].[ServiceCategories] ([Id], [CreatedAtUtc], [CreatedByUserId], [DescriptionEn], [DescriptionNe], [IconFileId], [IsActive], [NameEn], [NameNe], [PublicId], [SortOrder], [UpdatedAtUtc], [UpdatedByUserId])
    VALUES (1, ''2026-12-01T00:00:00.000Z'', NULL, NULL, NULL, NULL, CAST(0 AS bit), N''Plumbing'', NULL, ''01938f00-0a01-7b00-8000-000000000001'', 1, NULL, NULL),
    (2, ''2026-12-01T00:00:00.000Z'', NULL, NULL, NULL, NULL, CAST(0 AS bit), N''Electrical'', NULL, ''01938f00-0a01-7b00-8000-000000000002'', 2, NULL, NULL),
    (3, ''2026-12-01T00:00:00.000Z'', NULL, NULL, NULL, NULL, CAST(0 AS bit), N''Carpentry'', NULL, ''01938f00-0a01-7b00-8000-000000000003'', 3, NULL, NULL),
    (4, ''2026-12-01T00:00:00.000Z'', NULL, NULL, NULL, NULL, CAST(0 AS bit), N''Painting'', NULL, ''01938f00-0a01-7b00-8000-000000000004'', 4, NULL, NULL),
    (5, ''2026-12-01T00:00:00.000Z'', NULL, NULL, NULL, NULL, CAST(0 AS bit), N''Cleaning'', NULL, ''01938f00-0a01-7b00-8000-000000000005'', 5, NULL, NULL),
    (6, ''2026-12-01T00:00:00.000Z'', NULL, NULL, NULL, NULL, CAST(0 AS bit), N''Masonry'', NULL, ''01938f00-0a01-7b00-8000-000000000006'', 6, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAtUtc', N'CreatedByUserId', N'DescriptionEn', N'DescriptionNe', N'IconFileId', N'IsActive', N'NameEn', N'NameNe', N'PublicId', N'SortOrder', N'UpdatedAtUtc', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[cat].[ServiceCategories]'))
        SET IDENTITY_INSERT [cat].[ServiceCategories] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_CommissionRules_CategoryId_Current] ON [cat].[CommissionRules] ([CategoryId]) WHERE [EffectiveToUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE INDEX [IX_Files_UploadedByUserId] ON [fil].[Files] ([UploadedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Files_PublicId] ON [fil].[Files] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Files_StorageKey] ON [fil].[Files] ([StorageKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE INDEX [IX_ServiceCategories_IconFileId] ON [cat].[ServiceCategories] ([IconFileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ServiceCategories_PublicId] ON [cat].[ServiceCategories] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE INDEX [IX_Services_CategoryId_IsActive_SortOrder] ON [cat].[Services] ([CategoryId], [IsActive], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Services_PublicId] ON [cat].[Services] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [cat].[TR_CommissionRules_AppendOnly] ON [cat].[CommissionRules] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''cat.CommissionRules is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([CategoryId]) OR UPDATE([CommissionPercent]) OR UPDATE([EffectiveFromUtc]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''cat.CommissionRules is append-only: only EffectiveToUtc can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201054258_Catalog'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201054258_Catalog', N'9.0.15');
END;

COMMIT;
GO

