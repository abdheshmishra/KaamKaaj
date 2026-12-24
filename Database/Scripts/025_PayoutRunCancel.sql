BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224103527_PayoutRunCancel'
)
BEGIN
    DROP INDEX [UX_PayoutRuns_Period] ON [pay].[PayoutRuns];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224103527_PayoutRunCancel'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_PayoutRuns_Period] ON [pay].[PayoutRuns] ([PeriodStart], [PeriodEnd]) WHERE [Status] <> ''Cancelled''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224103527_PayoutRunCancel'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224103527_PayoutRunCancel', N'9.0.15');
END;

COMMIT;
GO

