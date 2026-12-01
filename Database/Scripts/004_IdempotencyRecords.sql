BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201055956_IdempotencyRecords'
)
BEGIN
    CREATE TABLE [ops].[IdempotencyRecords] (
        [UserId] bigint NOT NULL,
        [IdempotencyKey] varchar(64) NOT NULL,
        [Endpoint] varchar(200) NOT NULL,
        [RequestHash] varbinary(32) NOT NULL,
        [ResponseStatus] smallint NOT NULL,
        [ResponseBodyJson] nvarchar(max) NULL,
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        [UpdatedAtUtc] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY ([UserId], [IdempotencyKey]),
        CONSTRAINT [CK_IdempotencyRecords_ResponseBodyJson] CHECK ([ResponseBodyJson] IS NULL OR ISJSON([ResponseBodyJson]) = 1)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201055956_IdempotencyRecords'
)
BEGIN
    CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [ops].[IdempotencyRecords] ([ExpiresAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201055956_IdempotencyRecords'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201055956_IdempotencyRecords', N'9.0.15');
END;

COMMIT;
GO

