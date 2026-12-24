BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224154209_BookingSlotStartIndex'
)
BEGIN
    CREATE INDEX [IX_Bookings_SlotStart] ON [bkg].[Bookings] ([SlotStart]) INCLUDE ([ProviderId], [SlotEnd], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224154209_BookingSlotStartIndex'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224154209_BookingSlotStartIndex', N'9.0.23');
END;

COMMIT;
GO

