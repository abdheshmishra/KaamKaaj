BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    CREATE TABLE [prv].[CompanyInvitations] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [CompanyProviderId] bigint NOT NULL,
        [PhoneNumber] varchar(15) NOT NULL,
        [DisplayName] nvarchar(150) NULL,
        [TokenHash] varbinary(32) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [AcceptedByUserId] bigint NULL,
        [AcceptedAt] datetime2(3) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_CompanyInvitations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CompanyInvitations_AcceptedHasUser] CHECK ([Status] <> 'Accepted' OR ([AcceptedByUserId] IS NOT NULL AND [AcceptedAt] IS NOT NULL)),
        CONSTRAINT [CK_CompanyInvitations_Status] CHECK ([Status] IN ('Pending', 'Accepted', 'Expired', 'Revoked')),
        CONSTRAINT [FK_CompanyInvitations_Providers_CompanyProviderId] FOREIGN KEY ([CompanyProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CompanyInvitations_Users_AcceptedByUserId] FOREIGN KEY ([AcceptedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    CREATE INDEX [IX_CompanyInvitations_AcceptedByUserId] ON [prv].[CompanyInvitations] ([AcceptedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    CREATE INDEX [IX_CompanyInvitations_CompanyProviderId_Status] ON [prv].[CompanyInvitations] ([CompanyProviderId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    CREATE INDEX [IX_CompanyInvitations_PhoneNumber_Status] ON [prv].[CompanyInvitations] ([PhoneNumber], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_CompanyInvitations_CompanyProviderId_PhoneNumber_Pending] ON [prv].[CompanyInvitations] ([CompanyProviderId], [PhoneNumber]) WHERE [Status] = ''Pending''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CompanyInvitations_PublicId] ON [prv].[CompanyInvitations] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CompanyInvitations_TokenHash] ON [prv].[CompanyInvitations] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201092008_CompanyInvitations'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201092008_CompanyInvitations', N'9.0.15');
END;

COMMIT;
GO

