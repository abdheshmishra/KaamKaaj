BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    IF SCHEMA_ID(N'prv') IS NULL EXEC(N'CREATE SCHEMA [prv];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[Providers] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [Type] varchar(30) NOT NULL,
        [OwnerUserId] bigint NOT NULL,
        [DisplayName] nvarchar(150) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [IsOnDuty] bit NOT NULL,
        [ApprovedAtUtc] datetime2(3) NULL,
        [ReapplyAllowedAfterUtc] datetime2(3) NULL,
        [RatingAverage] decimal(3,2) NULL,
        [RatingCount] int NOT NULL DEFAULT 0,
        [CompletedJobCount] int NOT NULL DEFAULT 0,
        [ProfilePhotoFileId] bigint NULL,
        [BioEn] nvarchar(500) NULL,
        [BioNe] nvarchar(500) NULL,
        [MemberSince] date NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Providers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Providers_Status] CHECK ([Status] IN ('Draft', 'Submitted', 'UnderReview', 'ChangesRequested', 'Approved', 'Rejected', 'Suspended')),
        CONSTRAINT [CK_Providers_Type] CHECK ([Type] IN ('Individual', 'Company')),
        CONSTRAINT [FK_Providers_Files_ProfilePhotoFileId] FOREIGN KEY ([ProfilePhotoFileId]) REFERENCES [fil].[Files] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Providers_Users_OwnerUserId] FOREIGN KEY ([OwnerUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[WorkerProfiles] (
        [UserId] bigint NOT NULL,
        [LegalFullName] nvarchar(150) NOT NULL,
        [DateOfBirth] date NOT NULL,
        [Gender] varchar(20) NULL,
        [AddressText] nvarchar(300) NOT NULL,
        [HomeWardId] int NULL,
        [EmergencyContactName] nvarchar(150) NOT NULL,
        [EmergencyContactPhone] varchar(15) NOT NULL,
        [EmergencyContactRelation] nvarchar(50) NULL,
        [ExperienceYears] tinyint NULL,
        [IdVerifiedAtUtc] datetime2(3) NULL,
        [IdDocumentChangedPendingReview] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_WorkerProfiles] PRIMARY KEY ([UserId]),
        CONSTRAINT [FK_WorkerProfiles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WorkerProfiles_Wards_HomeWardId] FOREIGN KEY ([HomeWardId]) REFERENCES [geo].[Wards] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[AvailabilityRules] (
        [Id] bigint NOT NULL IDENTITY,
        [ProviderId] bigint NOT NULL,
        [MemberUserId] bigint NULL,
        [DayOfWeek] tinyint NOT NULL,
        [StartLocalTime] time(0) NOT NULL,
        [EndLocalTime] time(0) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_AvailabilityRules] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AvailabilityRules_DayOfWeek] CHECK ([DayOfWeek] BETWEEN 0 AND 6),
        CONSTRAINT [CK_AvailabilityRules_StartBeforeEnd] CHECK ([StartLocalTime] < [EndLocalTime]),
        CONSTRAINT [FK_AvailabilityRules_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AvailabilityRules_Users_MemberUserId] FOREIGN KEY ([MemberUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[CompanyMembers] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [CompanyProviderId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [MemberRole] varchar(30) NOT NULL,
        [Status] varchar(30) NOT NULL,
        [JoinedAtUtc] datetime2(3) NOT NULL,
        [DeactivatedAtUtc] datetime2(3) NULL,
        [DeactivatedByUserId] bigint NULL,
        [IsOnDuty] bit NOT NULL,
        [CanBeAssigned] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_CompanyMembers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CompanyMembers_MemberRole] CHECK ([MemberRole] IN ('CompanyAdmin', 'Member')),
        CONSTRAINT [CK_CompanyMembers_Status] CHECK ([Status] IN ('Active', 'Deactivated')),
        CONSTRAINT [FK_CompanyMembers_Providers_CompanyProviderId] FOREIGN KEY ([CompanyProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CompanyMembers_Users_DeactivatedByUserId] FOREIGN KEY ([DeactivatedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CompanyMembers_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[CompanyProfiles] (
        [ProviderId] bigint NOT NULL,
        [LegalName] nvarchar(200) NOT NULL,
        [TradeName] nvarchar(150) NOT NULL,
        [RegistrationNo] varchar(50) NOT NULL,
        [PanVatNo] varchar(20) NOT NULL,
        [OfficeAddressText] nvarchar(300) NOT NULL,
        [OfficeWardId] int NULL,
        [ContactPhone] varchar(15) NOT NULL,
        [RepresentativeUserId] bigint NOT NULL,
        [RepresentativeTitle] nvarchar(100) NOT NULL,
        [Email] nvarchar(256) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_CompanyProfiles] PRIMARY KEY ([ProviderId]),
        CONSTRAINT [FK_CompanyProfiles_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CompanyProfiles_Users_RepresentativeUserId] FOREIGN KEY ([RepresentativeUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CompanyProfiles_Wards_OfficeWardId] FOREIGN KEY ([OfficeWardId]) REFERENCES [geo].[Wards] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[ProviderApplications] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [Type] varchar(30) NOT NULL,
        [ApplicantUserId] bigint NOT NULL,
        [ProviderId] bigint NULL,
        [CompanyProviderId] bigint NULL,
        [Status] varchar(30) NOT NULL,
        [CurrentStep] varchar(30) NULL,
        [SubmittedAtUtc] datetime2(3) NULL,
        [ReviewStartedAtUtc] datetime2(3) NULL,
        [ReviewedByUserId] bigint NULL,
        [ReviewedAtUtc] datetime2(3) NULL,
        [DecisionReasonCodeId] int NULL,
        [DecisionNote] nvarchar(1000) NULL,
        [PreviousApplicationId] bigint NULL,
        [DraftJson] nvarchar(max) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_ProviderApplications] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProviderApplications_DecisionNote] CHECK ([Status] NOT IN ('Rejected', 'ChangesRequested') OR [DecisionNote] IS NOT NULL),
        CONSTRAINT [CK_ProviderApplications_DraftJson] CHECK ([DraftJson] IS NULL OR ISJSON([DraftJson]) = 1),
        CONSTRAINT [CK_ProviderApplications_Status] CHECK ([Status] IN ('Draft', 'Submitted', 'UnderReview', 'ChangesRequested', 'Approved', 'Rejected')),
        CONSTRAINT [CK_ProviderApplications_Type] CHECK ([Type] IN ('Individual', 'Company', 'Member', 'IdChange')),
        CONSTRAINT [FK_ProviderApplications_ProviderApplications_PreviousApplicationId] FOREIGN KEY ([PreviousApplicationId]) REFERENCES [prv].[ProviderApplications] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProviderApplications_Providers_CompanyProviderId] FOREIGN KEY ([CompanyProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProviderApplications_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProviderApplications_Users_ApplicantUserId] FOREIGN KEY ([ApplicantUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProviderApplications_Users_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[ProviderBadges] (
        [Id] bigint NOT NULL IDENTITY,
        [ProviderId] bigint NOT NULL,
        [PublicId] uniqueidentifier NOT NULL,
        [Badge] varchar(30) NOT NULL,
        [CategoryId] int NULL,
        [GrantedByUserId] bigint NULL,
        [GrantedAtUtc] datetime2(3) NOT NULL,
        [EvidenceNote] nvarchar(500) NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        [RevokedByUserId] bigint NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_ProviderBadges] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProviderBadges_Badge] CHECK ([Badge] IN ('PhoneVerified', 'IdVerified', 'BusinessVerified', 'SkillChecked')),
        CONSTRAINT [CK_ProviderBadges_CategoryId] CHECK ([Badge] <> 'SkillChecked' OR [CategoryId] IS NOT NULL),
        CONSTRAINT [FK_ProviderBadges_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProviderBadges_ServiceCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [cat].[ServiceCategories] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[ProviderServiceAreas] (
        [ProviderId] bigint NOT NULL,
        [WardId] int NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_ProviderServiceAreas] PRIMARY KEY ([ProviderId], [WardId]),
        CONSTRAINT [FK_ProviderServiceAreas_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProviderServiceAreas_Wards_WardId] FOREIGN KEY ([WardId]) REFERENCES [geo].[Wards] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[ProviderServices] (
        [ProviderId] bigint NOT NULL,
        [ServiceId] int NOT NULL,
        [Rate] decimal(18,2) NULL,
        [RateStatus] varchar(30) NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [ValidFromUtc] datetime2 GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
        [ValidToUtc] datetime2 GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_ProviderServices] PRIMARY KEY ([ProviderId], [ServiceId]),
        CONSTRAINT [CK_ProviderServices_RateStatus] CHECK ([RateStatus] IN ('Active', 'OutOfRange')),
        CONSTRAINT [FK_ProviderServices_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProviderServices_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [cat].[Services] ([Id]) ON DELETE NO ACTION,
        PERIOD FOR SYSTEM_TIME([ValidFromUtc], [ValidToUtc])
    ) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [prv].[ProviderServicesHistory]));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[ApplicationChecks] (
        [Id] bigint NOT NULL IDENTITY,
        [ApplicationId] bigint NOT NULL,
        [CheckCode] varchar(50) NOT NULL,
        [Passed] bit NOT NULL,
        [CheckedByUserId] bigint NOT NULL,
        [CheckedAtUtc] datetime2(3) NOT NULL,
        [Note] nvarchar(500) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_ApplicationChecks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApplicationChecks_ProviderApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [prv].[ProviderApplications] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ApplicationChecks_Users_CheckedByUserId] FOREIGN KEY ([CheckedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE TABLE [prv].[KycDocuments] (
        [Id] bigint NOT NULL IDENTITY,
        [ApplicationId] bigint NOT NULL,
        [OwnerUserId] bigint NOT NULL,
        [DocumentType] varchar(30) NOT NULL,
        [FileId] bigint NOT NULL,
        [ReviewStatus] varchar(30) NOT NULL,
        [DocumentNumber] nvarchar(50) NULL,
        [IssueDistrictId] smallint NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_KycDocuments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_KycDocuments_DocumentType] CHECK ([DocumentType] IN ('CitizenshipFront', 'CitizenshipBack', 'NationalIdFront', 'NationalIdBack', 'Selfie', 'CompanyRegistration', 'PanVatCertificate', 'AuthorityLetter', 'SkillCertificate', 'PastWorkPhoto')),
        CONSTRAINT [CK_KycDocuments_ReviewStatus] CHECK ([ReviewStatus] IN ('Pending', 'Accepted', 'Rejected')),
        CONSTRAINT [FK_KycDocuments_Districts_IssueDistrictId] FOREIGN KEY ([IssueDistrictId]) REFERENCES [geo].[Districts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_KycDocuments_Files_FileId] FOREIGN KEY ([FileId]) REFERENCES [fil].[Files] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_KycDocuments_ProviderApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [prv].[ProviderApplications] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_KycDocuments_Users_OwnerUserId] FOREIGN KEY ([OwnerUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ApplicationChecks_ApplicationId] ON [prv].[ApplicationChecks] ([ApplicationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ApplicationChecks_CheckedByUserId] ON [prv].[ApplicationChecks] ([CheckedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_AvailabilityRules_MemberUserId] ON [prv].[AvailabilityRules] ([MemberUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_AvailabilityRules_ProviderId_DayOfWeek] ON [prv].[AvailabilityRules] ([ProviderId], [DayOfWeek]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_CompanyMembers_CompanyProviderId] ON [prv].[CompanyMembers] ([CompanyProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_CompanyMembers_DeactivatedByUserId] ON [prv].[CompanyMembers] ([DeactivatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CompanyMembers_PublicId] ON [prv].[CompanyMembers] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_CompanyMembers_UserId_Active] ON [prv].[CompanyMembers] ([UserId]) WHERE [Status] = ''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_CompanyProfiles_OfficeWardId] ON [prv].[CompanyProfiles] ([OfficeWardId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_CompanyProfiles_RepresentativeUserId] ON [prv].[CompanyProfiles] ([RepresentativeUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CompanyProfiles_PanVatNo] ON [prv].[CompanyProfiles] ([PanVatNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CompanyProfiles_RegistrationNo] ON [prv].[CompanyProfiles] ([RegistrationNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_KycDocuments_ApplicationId] ON [prv].[KycDocuments] ([ApplicationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_KycDocuments_FileId] ON [prv].[KycDocuments] ([FileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_KycDocuments_IssueDistrictId] ON [prv].[KycDocuments] ([IssueDistrictId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_KycDocuments_OwnerUserId] ON [prv].[KycDocuments] ([OwnerUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderApplications_ApplicantUserId_Type] ON [prv].[ProviderApplications] ([ApplicantUserId], [Type]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderApplications_CompanyProviderId] ON [prv].[ProviderApplications] ([CompanyProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderApplications_PreviousApplicationId] ON [prv].[ProviderApplications] ([PreviousApplicationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderApplications_ProviderId] ON [prv].[ProviderApplications] ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderApplications_ReviewedByUserId] ON [prv].[ProviderApplications] ([ReviewedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderApplications_Status_SubmittedAtUtc] ON [prv].[ProviderApplications] ([Status], [SubmittedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ProviderApplications_PublicId] ON [prv].[ProviderApplications] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderBadges_CategoryId] ON [prv].[ProviderBadges] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ProviderBadges_Current] ON [prv].[ProviderBadges] ([ProviderId], [Badge], [CategoryId]) WHERE [RevokedAtUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ProviderBadges_PublicId] ON [prv].[ProviderBadges] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_Providers_ProfilePhotoFileId] ON [prv].[Providers] ([ProfilePhotoFileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_Providers_Status_Type] ON [prv].[Providers] ([Status], [Type]) INCLUDE ([RatingAverage], [RatingCount], [CompletedJobCount]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Providers_OwnerUserId_Individual] ON [prv].[Providers] ([OwnerUserId]) WHERE [Type] = ''Individual''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Providers_PublicId] ON [prv].[Providers] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderServiceAreas_WardId] ON [prv].[ProviderServiceAreas] ([WardId]) INCLUDE ([ProviderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_ProviderServices_ServiceId] ON [prv].[ProviderServices] ([ServiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    CREATE INDEX [IX_WorkerProfiles_HomeWardId] ON [prv].[WorkerProfiles] ([HomeWardId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [prv].[TR_ApplicationChecks_AppendOnly] ON [prv].[ApplicationChecks] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''prv.ApplicationChecks is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([ApplicationId]) OR UPDATE([CheckCode]) OR UPDATE([Passed]) OR UPDATE([CheckedByUserId]) OR UPDATE([CheckedAtUtc]) OR UPDATE([Note]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''prv.ApplicationChecks is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [prv].[TR_CompanyProfiles_CompanyOnly] ON [prv].[CompanyProfiles] AFTER INSERT, UPDATE AS
    BEGIN
        SET NOCOUNT ON;
        IF EXISTS (SELECT 1 FROM inserted i JOIN [prv].[Providers] p ON p.[Id] = i.[ProviderId] WHERE p.[Type] <> ''Company'')
            THROW 51002, ''prv.CompanyProfiles: the provider must be a company.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201060934_Providers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201060934_Providers', N'9.0.15');
END;

COMMIT;
GO

