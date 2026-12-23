BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    CREATE TABLE [com].[Notifications] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [UserId] bigint NOT NULL,
        [Side] varchar(30) NOT NULL,
        [Type] varchar(50) NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Body] nvarchar(500) NOT NULL,
        [DeepLink] varchar(300) NULL,
        [BookingId] bigint NULL,
        [CaseId] bigint NULL,
        [ReadAt] datetime2(3) NULL,
        [OutboxMessageId] bigint NULL,
        [DeliveredAt] datetime2(3) NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Notifications_Side] CHECK ([Side] IN ('Customer', 'Provider')),
        CONSTRAINT [FK_Notifications_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Notifications_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [trs].[Cases] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Notifications_OutboxMessages_OutboxMessageId] FOREIGN KEY ([OutboxMessageId]) REFERENCES [com].[OutboxMessages] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    CREATE INDEX [IX_Notifications_BookingId] ON [com].[Notifications] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    CREATE INDEX [IX_Notifications_CaseId] ON [com].[Notifications] ([CaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Notifications_NotDelivered] ON [com].[Notifications] ([DeliveredAt]) WHERE [DeliveredAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId_ReadAt_Id] ON [com].[Notifications] ([UserId], [ReadAt], [Id] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Notifications_OutboxMessageId_UserId] ON [com].[Notifications] ([OutboxMessageId], [UserId]) WHERE [OutboxMessageId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Notifications_PublicId] ON [com].[Notifications] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    UPDATE [com].[OutboxMessages] SET [Status] = 'Sent', [ProcessedAt] = SYSDATETIME(), [LastError] = N'Not sent: saved before notifications existed (D-096).' WHERE [Status] IN ('Pending', 'Failed');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223013835_Notifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223013835_Notifications', N'9.0.15');
END;

COMMIT;
GO

