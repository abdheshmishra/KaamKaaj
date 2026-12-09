BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209055521_BookingAssignments'
)
BEGIN
    CREATE TABLE [bkg].[BookingAssignments] (
        [Id] bigint NOT NULL IDENTITY,
        [BookingId] bigint NOT NULL,
        [ProviderId] bigint NOT NULL,
        [ProviderType] varchar(30) NOT NULL,
        [MemberUserId] bigint NULL,
        [SlotStart] datetime2(3) NOT NULL,
        [SlotEnd] datetime2(3) NOT NULL,
        [AssignedByUserId] bigint NOT NULL,
        [AssignedAt] datetime2(3) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [EndedAt] datetime2(3) NULL,
        [EndReason] varchar(30) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedByUserId] bigint NULL,
        CONSTRAINT [PK_BookingAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BookingAssignments_Ended] CHECK (([IsActive] = 1 AND [EndedAt] IS NULL AND [EndReason] IS NULL) OR ([IsActive] = 0 AND [EndedAt] IS NOT NULL AND [EndReason] IS NOT NULL)),
        CONSTRAINT [CK_BookingAssignments_EndReason] CHECK ([EndReason] IS NULL OR [EndReason] IN ('Reassigned', 'Cancelled', 'Completed')),
        CONSTRAINT [CK_BookingAssignments_Member] CHECK (([ProviderType] = 'Individual' AND [MemberUserId] IS NULL) OR ([ProviderType] = 'Company' AND [MemberUserId] IS NOT NULL)),
        CONSTRAINT [CK_BookingAssignments_ProviderType] CHECK ([ProviderType] IN ('Individual', 'Company')),
        CONSTRAINT [CK_BookingAssignments_Slot] CHECK ([SlotStart] < [SlotEnd]),
        CONSTRAINT [FK_BookingAssignments_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingAssignments_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingAssignments_Users_AssignedByUserId] FOREIGN KEY ([AssignedByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookingAssignments_Users_MemberUserId] FOREIGN KEY ([MemberUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209055521_BookingAssignments'
)
BEGIN
    CREATE INDEX [IX_BookingAssignments_AssignedByUserId] ON [bkg].[BookingAssignments] ([AssignedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209055521_BookingAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_BookingAssignments_BookingId_Active] ON [bkg].[BookingAssignments] ([BookingId]) WHERE [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209055521_BookingAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_BookingAssignments_Individual_SlotStart] ON [bkg].[BookingAssignments] ([ProviderId], [SlotStart]) WHERE [IsActive] = 1 AND [ProviderType] = ''Individual''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209055521_BookingAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_BookingAssignments_Member_SlotStart] ON [bkg].[BookingAssignments] ([MemberUserId], [SlotStart]) WHERE [IsActive] = 1 AND [MemberUserId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209055521_BookingAssignments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209055521_BookingAssignments', N'9.0.15');
END;

COMMIT;
GO

