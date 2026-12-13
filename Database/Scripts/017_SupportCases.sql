BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    IF SCHEMA_ID(N'trs') IS NULL EXEC(N'CREATE SCHEMA [trs];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE SEQUENCE [trs].[CaseNumberSeq] START WITH 1001 INCREMENT BY 1 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE TABLE [trs].[Cases] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [CaseNumber] varchar(20) NOT NULL,
        [Type] varchar(30) NOT NULL,
        [CategoryReasonCodeId] int NULL,
        [BookingId] bigint NULL,
        [RaisedByUserId] bigint NULL,
        [RaisedByRole] varchar(30) NOT NULL,
        [AgainstUserId] bigint NULL,
        [Status] varchar(30) NOT NULL,
        [AssignedToUserId] bigint NULL,
        [AssignedByUserId] bigint NULL,
        [AssignedAt] datetime2(3) NULL,
        [FirstResponseDueAt] datetime2(3) NOT NULL,
        [ResolutionDueAt] datetime2(3) NOT NULL,
        [FirstRespondedAt] datetime2(3) NULL,
        [ResolvedAt] datetime2(3) NULL,
        [EscalatedAt] datetime2(3) NULL,
        [InfoRequestDueAt] datetime2(3) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Cases] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Cases_Booking] CHECK (([Type] = 'ContactSupport' AND [BookingId] IS NULL) OR ([Type] <> 'ContactSupport' AND [BookingId] IS NOT NULL)),
        CONSTRAINT [CK_Cases_RaisedByRole] CHECK ([RaisedByRole] IN ('Customer', 'Provider', 'CompanyAdmin', 'Member', 'Support', 'Admin', 'System')),
        CONSTRAINT [CK_Cases_Status] CHECK ([Status] IN ('Open', 'UnderReview', 'AwaitingInformation', 'Resolved', 'Rejected')),
        CONSTRAINT [CK_Cases_Type] CHECK ([Type] IN ('Complaint', 'Dispute', 'ContactSupport', 'CompletionFollowUp', 'NoShow')),
        CONSTRAINT [FK_Cases_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Cases_ReasonCodes_CategoryReasonCodeId] FOREIGN KEY ([CategoryReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Cases_Users_AgainstUserId] FOREIGN KEY ([AgainstUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Cases_Users_AssignedByUserId] FOREIGN KEY ([AssignedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Cases_Users_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Cases_Users_RaisedByUserId] FOREIGN KEY ([RaisedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE TABLE [trs].[CaseMessages] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [CaseId] bigint NOT NULL,
        [AuthorUserId] bigint NULL,
        [Visibility] varchar(30) NOT NULL,
        [Body] nvarchar(2000) NULL,
        [FileId] bigint NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_CaseMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CaseMessages_Content] CHECK ([Body] IS NOT NULL OR [FileId] IS NOT NULL),
        CONSTRAINT [CK_CaseMessages_Visibility] CHECK ([Visibility] IN ('Parties', 'Internal')),
        CONSTRAINT [FK_CaseMessages_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [trs].[Cases] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CaseMessages_Files_FileId] FOREIGN KEY ([FileId]) REFERENCES [fil].[Files] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CaseMessages_Users_AuthorUserId] FOREIGN KEY ([AuthorUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_CaseMessages_AuthorUserId] ON [trs].[CaseMessages] ([AuthorUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_CaseMessages_CaseId_CreatedAt] ON [trs].[CaseMessages] ([CaseId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_CaseMessages_FileId] ON [trs].[CaseMessages] ([FileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CaseMessages_PublicId] ON [trs].[CaseMessages] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_Cases_AgainstUserId] ON [trs].[Cases] ([AgainstUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_Cases_AssignedByUserId] ON [trs].[Cases] ([AssignedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_Cases_AssignedToUserId] ON [trs].[Cases] ([AssignedToUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_Cases_BookingId] ON [trs].[Cases] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_Cases_CategoryReasonCodeId] ON [trs].[Cases] ([CategoryReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_Cases_RaisedByUserId] ON [trs].[Cases] ([RaisedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE INDEX [IX_Cases_Status_AssignedToUserId] ON [trs].[Cases] ([Status], [AssignedToUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Cases_CaseNumber] ON [trs].[Cases] ([CaseNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Cases_PublicId] ON [trs].[Cases] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [trs].[TR_CaseMessages_AppendOnly] ON [trs].[CaseMessages] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''trs.CaseMessages is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([PublicId]) OR UPDATE([CaseId]) OR UPDATE([AuthorUserId]) OR UPDATE([Visibility]) OR UPDATE([Body]) OR UPDATE([FileId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''trs.CaseMessages is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072515_SupportCases'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261213072515_SupportCases', N'9.0.15');
END;

COMMIT;
GO

