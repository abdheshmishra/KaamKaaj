BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073110_DaysOff'
)
BEGIN
    CREATE TABLE [prv].[DaysOff] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [ProviderId] bigint NOT NULL,
        [MemberUserId] bigint NULL,
        [LocalDate] date NOT NULL,
        [Note] nvarchar(200) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_DaysOff] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DaysOff_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DaysOff_Users_MemberUserId] FOREIGN KEY ([MemberUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073110_DaysOff'
)
BEGIN
    CREATE INDEX [IX_DaysOff_MemberUserId] ON [prv].[DaysOff] ([MemberUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073110_DaysOff'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_DaysOff_ProviderId_MemberUserId_LocalDate] ON [prv].[DaysOff] ([ProviderId], [MemberUserId], [LocalDate]) WHERE [MemberUserId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073110_DaysOff'
)
BEGIN
    CREATE UNIQUE INDEX [UX_DaysOff_PublicId] ON [prv].[DaysOff] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073110_DaysOff'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201073110_DaysOff', N'9.0.15');
END;

COMMIT;
GO

