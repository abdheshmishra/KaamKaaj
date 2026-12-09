BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209061538_BookingCodes'
)
BEGIN
    CREATE TABLE [bkg].[BookingOtps] (
        [Id] bigint NOT NULL IDENTITY,
        [BookingId] bigint NOT NULL,
        [Purpose] varchar(30) NOT NULL,
        [CodeEncrypted] varbinary(128) NOT NULL,
        [CodeHash] varbinary(32) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [AttemptCount] tinyint NOT NULL,
        [MaxAttempts] tinyint NOT NULL,
        [ConsumedAt] datetime2(3) NULL,
        [ConsumedByUserId] bigint NULL,
        [InvalidatedAt] datetime2(3) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_BookingOtps] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BookingOtps_Attempts] CHECK ([AttemptCount] <= [MaxAttempts]),
        CONSTRAINT [CK_BookingOtps_Purpose] CHECK ([Purpose] IN ('Arrival', 'Completion')),
        CONSTRAINT [FK_BookingOtps_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingOtps_Users_ConsumedByUserId] FOREIGN KEY ([ConsumedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209061538_BookingCodes'
)
BEGIN
    CREATE INDEX [IX_BookingOtps_ConsumedByUserId] ON [bkg].[BookingOtps] ([ConsumedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209061538_BookingCodes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_BookingOtps_BookingId_Purpose_Live] ON [bkg].[BookingOtps] ([BookingId], [Purpose]) WHERE [ConsumedAt] IS NULL AND [InvalidatedAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209061538_BookingCodes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209061538_BookingCodes', N'9.0.15');
END;

COMMIT;
GO

