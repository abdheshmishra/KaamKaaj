BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE TABLE [trs].[Reviews] (
        [Id] bigint NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [BookingId] bigint NOT NULL,
        [ReviewerUserId] bigint NOT NULL,
        [ProviderId] bigint NOT NULL,
        [MemberUserId] bigint NULL,
        [Rating] tinyint NOT NULL,
        [Comment] nvarchar(1000) NULL,
        [HiddenAt] datetime2(3) NULL,
        [HiddenByUserId] bigint NULL,
        [HiddenReasonCodeId] int NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_Reviews] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Reviews_Rating] CHECK ([Rating] BETWEEN 1 AND 5),
        CONSTRAINT [FK_Reviews_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bkg].[Bookings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reviews_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [prv].[Providers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reviews_ReasonCodes_HiddenReasonCodeId] FOREIGN KEY ([HiddenReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reviews_Users_HiddenByUserId] FOREIGN KEY ([HiddenByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reviews_Users_MemberUserId] FOREIGN KEY ([MemberUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reviews_Users_ReviewerUserId] FOREIGN KEY ([ReviewerUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE TABLE [trs].[ReviewReplies] (
        [Id] bigint NOT NULL IDENTITY,
        [ReviewId] bigint NOT NULL,
        [AuthorUserId] bigint NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [HiddenAt] datetime2(3) NULL,
        [HiddenByUserId] bigint NULL,
        [HiddenReasonCodeId] int NULL,
        [CreatedAt] datetime2(3) NOT NULL DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_ReviewReplies] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReviewReplies_ReasonCodes_HiddenReasonCodeId] FOREIGN KEY ([HiddenReasonCodeId]) REFERENCES [ops].[ReasonCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReviewReplies_Reviews_ReviewId] FOREIGN KEY ([ReviewId]) REFERENCES [trs].[Reviews] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReviewReplies_Users_AuthorUserId] FOREIGN KEY ([AuthorUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReviewReplies_Users_HiddenByUserId] FOREIGN KEY ([HiddenByUserId]) REFERENCES [idn].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_ReviewReplies_AuthorUserId] ON [trs].[ReviewReplies] ([AuthorUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_ReviewReplies_HiddenByUserId] ON [trs].[ReviewReplies] ([HiddenByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_ReviewReplies_HiddenReasonCodeId] ON [trs].[ReviewReplies] ([HiddenReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ReviewReplies_ReviewId] ON [trs].[ReviewReplies] ([ReviewId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_Reviews_HiddenByUserId] ON [trs].[Reviews] ([HiddenByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_Reviews_HiddenReasonCodeId] ON [trs].[Reviews] ([HiddenReasonCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_Reviews_MemberUserId] ON [trs].[Reviews] ([MemberUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_Reviews_ProviderId_HiddenAt_CreatedAt] ON [trs].[Reviews] ([ProviderId], [HiddenAt], [CreatedAt] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE INDEX [IX_Reviews_ReviewerUserId_CreatedAt] ON [trs].[Reviews] ([ReviewerUserId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Reviews_BookingId_ReviewerUserId] ON [trs].[Reviews] ([BookingId], [ReviewerUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Reviews_PublicId] ON [trs].[Reviews] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [trs].[TR_Reviews_AppendOnly] ON [trs].[Reviews] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''trs.Reviews is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([PublicId]) OR UPDATE([BookingId]) OR UPDATE([ReviewerUserId]) OR UPDATE([ProviderId]) OR UPDATE([MemberUserId]) OR UPDATE([Rating]) OR UPDATE([Comment]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''trs.Reviews is append-only: only HiddenAt, HiddenByUserId, HiddenReasonCodeId can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [trs].[TR_ReviewReplies_AppendOnly] ON [trs].[ReviewReplies] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''trs.ReviewReplies is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([ReviewId]) OR UPDATE([AuthorUserId]) OR UPDATE([Body]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''trs.ReviewReplies is append-only: only HiddenAt, HiddenByUserId, HiddenReasonCodeId can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216030345_Reviews'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216030345_Reviews', N'9.0.15');
END;

COMMIT;
GO

