BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201045730_AuditLog'
)
BEGIN
    IF SCHEMA_ID(N'ops') IS NULL EXEC(N'CREATE SCHEMA [ops];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201045730_AuditLog'
)
BEGIN
    CREATE TABLE [ops].[AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [OccurredAtUtc] datetime2(3) NOT NULL,
        [ActorUserId] bigint NULL,
        [ActorRole] varchar(30) NOT NULL,
        [Action] varchar(100) NOT NULL,
        [EntityType] varchar(50) NOT NULL,
        [EntityId] varchar(50) NOT NULL,
        [BeforeJson] nvarchar(max) NULL,
        [AfterJson] nvarchar(max) NULL,
        [ReasonCodeId] smallint NULL,
        [Note] nvarchar(1000) NULL,
        [IpAddress] varchar(45) NULL,
        [CorrelationId] varchar(64) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CreatedByUserId] bigint NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AuditLogs_AfterJson] CHECK ([AfterJson] IS NULL OR ISJSON([AfterJson]) = 1),
        CONSTRAINT [CK_AuditLogs_BeforeJson] CHECK ([BeforeJson] IS NULL OR ISJSON([BeforeJson]) = 1)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201045730_AuditLog'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_Action_OccurredAtUtc] ON [ops].[AuditLogs] ([Action], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201045730_AuditLog'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_ActorUserId_OccurredAtUtc] ON [ops].[AuditLogs] ([ActorUserId], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201045730_AuditLog'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_EntityType_EntityId_OccurredAtUtc] ON [ops].[AuditLogs] ([EntityType], [EntityId], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201045730_AuditLog'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [ops].[TR_AuditLogs_AppendOnly] ON [ops].[AuditLogs] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''ops.AuditLogs is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([OccurredAtUtc]) OR UPDATE([ActorUserId]) OR UPDATE([ActorRole]) OR UPDATE([Action]) OR UPDATE([EntityType]) OR UPDATE([EntityId]) OR UPDATE([BeforeJson]) OR UPDATE([AfterJson]) OR UPDATE([ReasonCodeId]) OR UPDATE([Note]) OR UPDATE([IpAddress]) OR UPDATE([CorrelationId]) OR UPDATE([CreatedAtUtc]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''ops.AuditLogs is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201045730_AuditLog'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201045730_AuditLog', N'9.0.15');
END;

COMMIT;
GO

