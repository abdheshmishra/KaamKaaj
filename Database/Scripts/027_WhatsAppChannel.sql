BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226065339_WhatsAppChannel'
)
BEGIN
    ALTER TABLE [com].[OutboxMessages] DROP CONSTRAINT [CK_OutboxMessages_Channel];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226065339_WhatsAppChannel'
)
BEGIN
    EXEC(N'ALTER TABLE [com].[OutboxMessages] ADD CONSTRAINT [CK_OutboxMessages_Channel] CHECK ([Channel] IS NULL OR [Channel] IN (''Push'', ''Sms'', ''SignalR'', ''Email'', ''Internal'', ''WhatsApp''))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226065339_WhatsAppChannel'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226065339_WhatsAppChannel', N'9.0.23');
END;

COMMIT;
GO

