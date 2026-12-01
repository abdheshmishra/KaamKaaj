BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    DROP TRIGGER IF EXISTS [idn].[TR_TermsAcceptances_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    ALTER TABLE [prv].[AvailabilityRules] DROP CONSTRAINT [CK_AvailabilityRules_StartBeforeEnd];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC sp_rename N'[prv].[WorkerProfiles].[IdDocumentChangedPendingReview]', N'IdChangePendingReview', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC sp_rename N'[idn].[TermsAcceptances].[AgeConfirmed18]', N'ConfirmedOver18', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC sp_rename N'[prv].[DaysOff].[LocalDate]', N'OffDate', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC sp_rename N'[prv].[DaysOff].[UX_DaysOff_ProviderId_MemberUserId_LocalDate]', N'UX_DaysOff_ProviderId_MemberUserId_OffDate', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC sp_rename N'[prv].[AvailabilityRules].[StartLocalTime]', N'StartTime', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC sp_rename N'[prv].[AvailabilityRules].[EndLocalTime]', N'EndTime', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC(N'ALTER TABLE [prv].[AvailabilityRules] ADD CONSTRAINT [CK_AvailabilityRules_StartBeforeEnd] CHECK ([StartTime] < [EndTime])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_TermsAcceptances_AppendOnly] ON [idn].[TermsAcceptances] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.TermsAcceptances is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([DocumentType]) OR UPDATE([DocumentVersion]) OR UPDATE([ConfirmedOver18]) OR UPDATE([AcceptedAt]) OR UPDATE([IpAddress]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.TermsAcceptances is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201082336_ClearerColumnNames'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201082336_ClearerColumnNames', N'9.0.15');
END;

COMMIT;
GO

