IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    IF SCHEMA_ID(N'idn') IS NULL EXEC(N'CREATE SCHEMA [idn];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    IF SCHEMA_ID(N'geo') IS NULL EXEC(N'CREATE SCHEMA [geo];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[Permissions] (
        [Id] smallint NOT NULL,
        [Code] varchar(50) NOT NULL,
        [Description] nvarchar(200) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [geo].[Provinces] (
        [Id] smallint NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [NameNe] nvarchar(100) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Provinces] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[Roles] (
        [Id] smallint NOT NULL,
        [Code] varchar(30) NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[Users] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [PhoneNumber] varchar(15) NULL,
        [PhoneVerifiedAtUtc] datetime2(3) NULL,
        [FullName] nvarchar(150) NULL,
        [Email] nvarchar(256) NULL,
        [PreferredLanguage] char(2) NOT NULL DEFAULT 'en',
        [Status] varchar(30) NOT NULL,
        [IsStaff] bit NOT NULL,
        [PasswordHash] nvarchar(256) NULL,
        [MustChangePassword] bit NOT NULL,
        [FailedLoginCount] tinyint NOT NULL DEFAULT CAST(0 AS tinyint),
        [LockedUntilUtc] datetime2(3) NULL,
        [LastLoginAtUtc] datetime2(3) NULL,
        [DeletionRequestedAtUtc] datetime2(3) NULL,
        [AnonymisedAtUtc] datetime2(3) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Users_Email] CHECK ([IsStaff] = 0 OR [Email] IS NOT NULL),
        CONSTRAINT [CK_Users_PasswordHash] CHECK ([IsStaff] = 1 OR [PasswordHash] IS NULL),
        CONSTRAINT [CK_Users_PreferredLanguage] CHECK ([PreferredLanguage] IN ('en', 'ne')),
        CONSTRAINT [CK_Users_Status] CHECK ([Status] IN ('PendingProfile', 'Active', 'Restricted', 'Suspended', 'Deactivated', 'Anonymised'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [geo].[Districts] (
        [Id] smallint NOT NULL,
        [ProvinceId] smallint NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [NameNe] nvarchar(100) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Districts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Districts_Provinces_ProvinceId] FOREIGN KEY ([ProvinceId]) REFERENCES [geo].[Provinces] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[NotificationPreferences] (
        [UserId] bigint NOT NULL,
        [MarketingOptIn] bit NOT NULL DEFAULT CAST(0 AS bit),
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_NotificationPreferences] PRIMARY KEY ([UserId]),
        CONSTRAINT [FK_NotificationPreferences_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[OtpRequests] (
        [Id] bigint NOT NULL IDENTITY,
        [PhoneNumber] varchar(15) NOT NULL,
        [UserId] bigint NULL,
        [Purpose] varchar(30) NOT NULL,
        [CodeHash] varbinary(32) NOT NULL,
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [AttemptCount] tinyint NOT NULL DEFAULT CAST(0 AS tinyint),
        [MaxAttempts] tinyint NOT NULL DEFAULT CAST(5 AS tinyint),
        [ConsumedAtUtc] datetime2(3) NULL,
        [InvalidatedAtUtc] datetime2(3) NULL,
        [RequestIp] varchar(45) NULL,
        [DeviceId] varchar(64) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_OtpRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_OtpRequests_Purpose] CHECK ([Purpose] IN ('Login', 'PhoneChangeOld', 'PhoneChangeNew', 'AccountDeletion', 'StaffLogin')),
        CONSTRAINT [FK_OtpRequests_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[StaffPasswordLinks] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [Purpose] varchar(30) NOT NULL,
        [TokenHash] varbinary(32) NOT NULL,
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [UsedAtUtc] datetime2(3) NULL,
        [IssuedByUserId] bigint NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_StaffPasswordLinks] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StaffPasswordLinks_Purpose] CHECK ([Purpose] IN ('SetUp', 'Reset')),
        CONSTRAINT [FK_StaffPasswordLinks_Users_IssuedByUserId] FOREIGN KEY ([IssuedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StaffPasswordLinks_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[StaffPermissions] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [PermissionId] smallint NOT NULL,
        [GrantedByUserId] bigint NOT NULL,
        [GrantedAtUtc] datetime2(3) NOT NULL,
        [RevokedByUserId] bigint NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_StaffPermissions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StaffPermissions_GrantedByUserId] CHECK ([GrantedByUserId] <> [UserId]),
        CONSTRAINT [FK_StaffPermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [idn].[Permissions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StaffPermissions_Users_GrantedByUserId] FOREIGN KEY ([GrantedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StaffPermissions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[TermsAcceptances] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [DocumentType] varchar(30) NOT NULL,
        [DocumentVersion] varchar(20) NOT NULL,
        [AgeConfirmed18] bit NOT NULL,
        [AcceptedAtUtc] datetime2(3) NOT NULL,
        [IpAddress] varchar(45) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_TermsAcceptances] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TermsAcceptances_DocumentType] CHECK ([DocumentType] IN ('Terms', 'Privacy', 'ProviderAgreement')),
        CONSTRAINT [FK_TermsAcceptances_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[UserRoles] (
        [UserId] bigint NOT NULL,
        [RoleId] smallint NOT NULL,
        [GrantedAtUtc] datetime2(3) NOT NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_UserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_UserRoles_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [idn].[Roles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserRoles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[UserSessions] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [UserId] bigint NOT NULL,
        [ActiveRoleId] smallint NOT NULL,
        [App] varchar(30) NOT NULL,
        [DeviceName] nvarchar(100) NULL,
        [Platform] varchar(20) NULL,
        [LastSeenAtUtc] datetime2(3) NOT NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        [RevokedReason] varchar(30) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_UserSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_UserSessions_App] CHECK ([App] IN ('CustomerApp', 'ProviderApp', 'CustomerWeb', 'ProviderWeb', 'AdminWeb')),
        CONSTRAINT [FK_UserSessions_Roles_ActiveRoleId] FOREIGN KEY ([ActiveRoleId]) REFERENCES [idn].[Roles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserSessions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [geo].[Municipalities] (
        [Id] int NOT NULL,
        [DistrictId] smallint NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [NameNe] nvarchar(100) NOT NULL,
        [Type] varchar(30) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Municipalities] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Municipalities_Type] CHECK ([Type] IN ('Metropolitan', 'SubMetropolitan', 'Municipality', 'RuralMunicipality')),
        CONSTRAINT [FK_Municipalities_Districts_DistrictId] FOREIGN KEY ([DistrictId]) REFERENCES [geo].[Districts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[DeviceTokens] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [SessionId] bigint NULL,
        [App] varchar(30) NOT NULL,
        [Platform] varchar(20) NOT NULL,
        [Token] varchar(512) NOT NULL,
        [LastSeenAtUtc] datetime2(3) NOT NULL,
        [DisabledAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_DeviceTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DeviceTokens_App] CHECK ([App] IN ('CustomerApp', 'ProviderApp', 'CustomerWeb', 'ProviderWeb', 'AdminWeb')),
        CONSTRAINT [CK_DeviceTokens_Platform] CHECK ([Platform] IN ('android', 'ios', 'web')),
        CONSTRAINT [FK_DeviceTokens_UserSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [idn].[UserSessions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DeviceTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [idn].[RefreshTokens] (
        [Id] bigint NOT NULL IDENTITY,
        [SessionId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [TokenHash] varbinary(32) NOT NULL,
        [FamilyId] uniqueidentifier NOT NULL,
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [UsedAtUtc] datetime2(3) NULL,
        [ReplacedByTokenId] bigint NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RefreshTokens_RefreshTokens_ReplacedByTokenId] FOREIGN KEY ([ReplacedByTokenId]) REFERENCES [idn].[RefreshTokens] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RefreshTokens_UserSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [idn].[UserSessions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RefreshTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE TABLE [geo].[Wards] (
        [Id] int NOT NULL IDENTITY,
        [MunicipalityId] int NOT NULL,
        [WardNo] tinyint NOT NULL,
        [IsEnabled] bit NOT NULL,
        [ValidFromUtc] datetime2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
        [ValidToUtc] datetime2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Wards] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Wards_Municipalities_MunicipalityId] FOREIGN KEY ([MunicipalityId]) REFERENCES [geo].[Municipalities] ([Id]) ON DELETE NO ACTION,
        PERIOD FOR SYSTEM_TIME([ValidFromUtc], [ValidToUtc])
    ) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [geo].[WardsHistory]));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAtUtc', N'CreatedByUserId', N'Description', N'UpdatedAtUtc', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[idn].[Permissions]'))
        SET IDENTITY_INSERT [idn].[Permissions] ON;
    EXEC(N'INSERT INTO [idn].[Permissions] ([Id], [Code], [CreatedAtUtc], [CreatedByUserId], [Description], [UpdatedAtUtc], [UpdatedByUserId])
    VALUES (CAST(1 AS smallint), ''dashboard.view'', ''2026-12-01T00:00:00.000Z'', NULL, N''View the admin dashboard'', NULL, NULL),
    (CAST(2 AS smallint), ''kyc.review'', ''2026-12-01T00:00:00.000Z'', NULL, N''Review provider applications and identity documents'', NULL, NULL),
    (CAST(3 AS smallint), ''catalog.manage'', ''2026-12-01T00:00:00.000Z'', NULL, N''Manage categories and services'', NULL, NULL),
    (CAST(4 AS smallint), ''pricing.manage'', ''2026-12-01T00:00:00.000Z'', NULL, N''Manage price ranges and commission rules'', NULL, NULL),
    (CAST(5 AS smallint), ''users.view'', ''2026-12-01T00:00:00.000Z'', NULL, N''View user accounts'', NULL, NULL),
    (CAST(6 AS smallint), ''users.restrict'', ''2026-12-01T00:00:00.000Z'', NULL, N''Restrict, suspend or reactivate user accounts'', NULL, NULL),
    (CAST(7 AS smallint), ''bookings.view'', ''2026-12-01T00:00:00.000Z'', NULL, N''View all bookings'', NULL, NULL),
    (CAST(8 AS smallint), ''bookings.cancel'', ''2026-12-01T00:00:00.000Z'', NULL, N''Cancel bookings on behalf of users'', NULL, NULL),
    (CAST(9 AS smallint), ''bookings.complete-manual'', ''2026-12-01T00:00:00.000Z'', NULL, N''Complete a booking manually'', NULL, NULL),
    (CAST(10 AS smallint), ''disputes.view'', ''2026-12-01T00:00:00.000Z'', NULL, N''View disputes'', NULL, NULL),
    (CAST(11 AS smallint), ''disputes.resolve'', ''2026-12-01T00:00:00.000Z'', NULL, N''Resolve disputes'', NULL, NULL),
    (CAST(12 AS smallint), ''refunds.approve'', ''2026-12-01T00:00:00.000Z'', NULL, N''Approve refunds'', NULL, NULL),
    (CAST(13 AS smallint), ''payments.view'', ''2026-12-01T00:00:00.000Z'', NULL, N''View payments'', NULL, NULL),
    (CAST(14 AS smallint), ''payments.reconcile'', ''2026-12-01T00:00:00.000Z'', NULL, N''Reconcile payments with the payment provider'', NULL, NULL),
    (CAST(15 AS smallint), ''payouts.manage'', ''2026-12-01T00:00:00.000Z'', NULL, N''Manage provider payouts'', NULL, NULL),
    (CAST(16 AS smallint), ''fraud.manage'', ''2026-12-01T00:00:00.000Z'', NULL, N''Manage fraud flags'', NULL, NULL),
    (CAST(17 AS smallint), ''reviews.moderate'', ''2026-12-01T00:00:00.000Z'', NULL, N''Moderate reviews'', NULL, NULL),
    (CAST(18 AS smallint), ''reports.view'', ''2026-12-01T00:00:00.000Z'', NULL, N''View reports'', NULL, NULL),
    (CAST(19 AS smallint), ''audit.view'', ''2026-12-01T00:00:00.000Z'', NULL, N''View the audit log'', NULL, NULL),
    (CAST(20 AS smallint), ''settings.manage'', ''2026-12-01T00:00:00.000Z'', NULL, N''Change system settings'', NULL, NULL),
    (CAST(21 AS smallint), ''staff.manage'', ''2026-12-01T00:00:00.000Z'', NULL, N''Manage staff accounts and their permissions'', NULL, NULL),
    (CAST(22 AS smallint), ''cases.assign'', ''2026-12-01T00:00:00.000Z'', NULL, N''Assign support cases to agents'', NULL, NULL),
    (CAST(23 AS smallint), ''cases.assigned'', ''2026-12-01T00:00:00.000Z'', NULL, N''Work on support cases assigned to them'', NULL, NULL),
    (CAST(24 AS smallint), ''bookings.view-limited'', ''2026-12-01T00:00:00.000Z'', NULL, N''View limited booking details for an assigned case'', NULL, NULL),
    (CAST(25 AS smallint), ''chat.read-for-assigned-case'', ''2026-12-01T00:00:00.000Z'', NULL, N''Read the booking chat for an assigned case'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAtUtc', N'CreatedByUserId', N'Description', N'UpdatedAtUtc', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[idn].[Permissions]'))
        SET IDENTITY_INSERT [idn].[Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Name') AND [object_id] = OBJECT_ID(N'[idn].[Roles]'))
        SET IDENTITY_INSERT [idn].[Roles] ON;
    EXEC(N'INSERT INTO [idn].[Roles] ([Id], [Code], [Name])
    VALUES (CAST(1 AS smallint), ''Customer'', N''Customer''),
    (CAST(2 AS smallint), ''IndividualWorker'', N''Individual worker''),
    (CAST(3 AS smallint), ''CompanyAdmin'', N''Company admin''),
    (CAST(4 AS smallint), ''CompanyMember'', N''Company team member''),
    (CAST(5 AS smallint), ''Admin'', N''Admin''),
    (CAST(6 AS smallint), ''SupportAgent'', N''Support agent'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Name') AND [object_id] = OBJECT_ID(N'[idn].[Roles]'))
        SET IDENTITY_INSERT [idn].[Roles] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_DeviceTokens_SessionId] ON [idn].[DeviceTokens] ([SessionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_DeviceTokens_UserId] ON [idn].[DeviceTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_DeviceTokens_Token] ON [idn].[DeviceTokens] ([Token]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_Districts_ProvinceId] ON [geo].[Districts] ([ProvinceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_Municipalities_DistrictId] ON [geo].[Municipalities] ([DistrictId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_OtpRequests_PhoneNumber_Purpose_CreatedAtUtc] ON [idn].[OtpRequests] ([PhoneNumber], [Purpose], [CreatedAtUtc] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_OtpRequests_UserId] ON [idn].[OtpRequests] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Permissions_Code] ON [idn].[Permissions] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_FamilyId] ON [idn].[RefreshTokens] ([FamilyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_ReplacedByTokenId] ON [idn].[RefreshTokens] ([ReplacedByTokenId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_SessionId] ON [idn].[RefreshTokens] ([SessionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_UserId] ON [idn].[RefreshTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_RefreshTokens_TokenHash] ON [idn].[RefreshTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Roles_Code] ON [idn].[Roles] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_StaffPasswordLinks_IssuedByUserId] ON [idn].[StaffPasswordLinks] ([IssuedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_StaffPasswordLinks_UserId] ON [idn].[StaffPasswordLinks] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_StaffPasswordLinks_TokenHash] ON [idn].[StaffPasswordLinks] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_StaffPermissions_GrantedByUserId] ON [idn].[StaffPermissions] ([GrantedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_StaffPermissions_PermissionId] ON [idn].[StaffPermissions] ([PermissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_StaffPermissions_UserId_PermissionId_Active] ON [idn].[StaffPermissions] ([UserId], [PermissionId]) WHERE [RevokedAtUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_TermsAcceptances_UserId] ON [idn].[TermsAcceptances] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_UserRoles_RoleId] ON [idn].[UserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_Users_Status] ON [idn].[Users] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Users_Email] ON [idn].[Users] ([Email]) WHERE [Email] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Users_PhoneNumber_NonStaff] ON [idn].[Users] ([PhoneNumber]) WHERE [PhoneNumber] IS NOT NULL AND [IsStaff] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Users_PhoneNumber_Staff] ON [idn].[Users] ([PhoneNumber]) WHERE [PhoneNumber] IS NOT NULL AND [IsStaff] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Users_PublicId] ON [idn].[Users] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_UserSessions_ActiveRoleId] ON [idn].[UserSessions] ([ActiveRoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE INDEX [IX_UserSessions_UserId_RevokedAtUtc] ON [idn].[UserSessions] ([UserId], [RevokedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_UserSessions_PublicId] ON [idn].[UserSessions] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Wards_MunicipalityId_WardNo] ON [geo].[Wards] ([MunicipalityId], [WardNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_StaffPermissions_AppendOnly] ON [idn].[StaffPermissions] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.StaffPermissions is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([PermissionId]) OR UPDATE([GrantedByUserId]) OR UPDATE([GrantedAtUtc]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.StaffPermissions is append-only: only RevokedByUserId, RevokedAtUtc can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_OtpRequests_AppendOnly] ON [idn].[OtpRequests] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.OtpRequests is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([PhoneNumber]) OR UPDATE([UserId]) OR UPDATE([Purpose]) OR UPDATE([CodeHash]) OR UPDATE([ExpiresAtUtc]) OR UPDATE([MaxAttempts]) OR UPDATE([RequestIp]) OR UPDATE([DeviceId]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.OtpRequests is append-only: only AttemptCount, ConsumedAtUtc, InvalidatedAtUtc can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_RefreshTokens_AppendOnly] ON [idn].[RefreshTokens] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.RefreshTokens is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([SessionId]) OR UPDATE([UserId]) OR UPDATE([TokenHash]) OR UPDATE([FamilyId]) OR UPDATE([ExpiresAtUtc]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.RefreshTokens is append-only: only UsedAtUtc, ReplacedByTokenId, RevokedAtUtc can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_TermsAcceptances_AppendOnly] ON [idn].[TermsAcceptances] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.TermsAcceptances is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([DocumentType]) OR UPDATE([DocumentVersion]) OR UPDATE([AgeConfirmed18]) OR UPDATE([AcceptedAtUtc]) OR UPDATE([IpAddress]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.TermsAcceptances is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201035120_IdentityAndLocations'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201035120_IdentityAndLocations', N'9.0.15');
END;

COMMIT;
GO

