BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224043739_ReviewHideReasons'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] ON;
    EXEC(N'INSERT INTO [ops].[ReasonCodes] ([Id], [Code], [CreatedAt], [CreatedByUserId], [IsActive], [IsCustomerCaused], [LabelEn], [LabelNe], [ListCode], [RequiresText], [SortOrder], [UpdatedAt], [UpdatedByUserId])
    VALUES (66, ''personal-information'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Contains personal information'', NULL, ''review-hide'', CAST(0 AS bit), 1, NULL, NULL),
    (67, ''abusive-language'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Abusive or hateful language'', NULL, ''review-hide'', CAST(0 AS bit), 2, NULL, NULL),
    (68, ''fake-or-spam'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Fake or spam'', NULL, ''review-hide'', CAST(0 AS bit), 3, NULL, NULL),
    (69, ''not-about-the-job'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Not about the job'', NULL, ''review-hide'', CAST(0 AS bit), 4, NULL, NULL),
    (70, ''off-platform-payment'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Asks to pay outside the app'', NULL, ''review-hide'', CAST(0 AS bit), 5, NULL, NULL),
    (71, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''review-hide'', CAST(1 AS bit), 6, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224043739_ReviewHideReasons'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224043739_ReviewHideReasons', N'9.0.15');
END;

COMMIT;
GO

