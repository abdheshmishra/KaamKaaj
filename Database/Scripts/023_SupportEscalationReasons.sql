BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224031314_SupportEscalationReasons'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] ON;
    EXEC(N'INSERT INTO [ops].[ReasonCodes] ([Id], [Code], [CreatedAt], [CreatedByUserId], [IsActive], [IsCustomerCaused], [LabelEn], [LabelNe], [ListCode], [RequiresText], [SortOrder], [UpdatedAt], [UpdatedByUserId])
    VALUES (61, ''needs-refund-decision'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Needs a refund decision'', NULL, ''support-escalation'', CAST(0 AS bit), 1, NULL, NULL),
    (62, ''needs-manual-completion'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Needs manual completion'', NULL, ''support-escalation'', CAST(0 AS bit), 2, NULL, NULL),
    (63, ''safety-concern'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Safety concern'', NULL, ''support-escalation'', CAST(0 AS bit), 3, NULL, NULL),
    (64, ''needs-account-action'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Needs action on an account'', NULL, ''support-escalation'', CAST(0 AS bit), 4, NULL, NULL),
    (65, ''other'', ''2026-12-01T05:45:00.000'', NULL, CAST(1 AS bit), NULL, N''Other'', NULL, ''support-escalation'', CAST(1 AS bit), 5, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'IsActive', N'IsCustomerCaused', N'LabelEn', N'LabelNe', N'ListCode', N'RequiresText', N'SortOrder', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ops].[ReasonCodes]'))
        SET IDENTITY_INSERT [ops].[ReasonCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224031314_SupportEscalationReasons'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224031314_SupportEscalationReasons', N'9.0.15');
END;

COMMIT;
GO

