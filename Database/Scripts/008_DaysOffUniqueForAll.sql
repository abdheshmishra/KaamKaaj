BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073141_DaysOffUniqueForAll'
)
BEGIN
    DROP INDEX [UX_DaysOff_ProviderId_MemberUserId_LocalDate] ON [prv].[DaysOff];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073141_DaysOffUniqueForAll'
)
BEGIN
    CREATE UNIQUE INDEX [UX_DaysOff_ProviderId_MemberUserId_LocalDate] ON [prv].[DaysOff] ([ProviderId], [MemberUserId], [LocalDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201073141_DaysOffUniqueForAll'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201073141_DaysOffUniqueForAll', N'9.0.15');
END;

COMMIT;
GO

