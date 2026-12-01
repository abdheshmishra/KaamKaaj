BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP TRIGGER IF EXISTS [idn].[TR_StaffPermissions_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP TRIGGER IF EXISTS [idn].[TR_OtpRequests_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP TRIGGER IF EXISTS [idn].[TR_RefreshTokens_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP TRIGGER IF EXISTS [idn].[TR_TermsAcceptances_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP TRIGGER IF EXISTS [cat].[TR_CommissionRules_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP TRIGGER IF EXISTS [prv].[TR_ApplicationChecks_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP TRIGGER IF EXISTS [ops].[TR_AuditLogs_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN

    DECLARE @sql nvarchar(max) = N'';
    SELECT @sql = @sql + N'UPDATE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' SET ' + QUOTENAME(c.name)
        + N' = DATEADD(MINUTE, 345, ' + QUOTENAME(c.name) + N') WHERE ' + QUOTENAME(c.name) + N' IS NOT NULL;' + CHAR(10)
    FROM sys.columns c
    JOIN sys.tables t ON t.object_id = c.object_id
    JOIN sys.schemas s ON s.schema_id = t.schema_id
    JOIN sys.types ty ON ty.user_type_id = c.user_type_id
    WHERE s.name IN (N'idn', N'geo', N'fil', N'cat', N'prv', N'ops')
      AND ty.name = N'datetime2' AND c.scale = 3 AND t.temporal_type <> 1 AND c.generated_always_type = 0;
    EXEC sp_executesql @sql;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP INDEX [UX_StaffPermissions_UserId_PermissionId_Active] ON [idn].[StaffPermissions];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP INDEX [IX_ProviderServiceAreas_WardId] ON [prv].[ProviderServiceAreas];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP INDEX [UX_ProviderBadges_Current] ON [prv].[ProviderBadges];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DROP INDEX [UX_CommissionRules_CategoryId_Current] ON [cat].[CommissionRules];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[WorkerProfiles].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[WorkerProfiles].[IdVerifiedAtUtc]', N'IdVerifiedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[WorkerProfiles].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Wards].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Wards].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserSessions].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserSessions].[RevokedAtUtc]', N'RevokedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserSessions].[LastSeenAtUtc]', N'LastSeenAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserSessions].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserSessions].[IX_UserSessions_UserId_RevokedAtUtc]', N'IX_UserSessions_UserId_RevokedAt', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Users].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Users].[PhoneVerifiedAtUtc]', N'PhoneVerifiedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Users].[LockedUntilUtc]', N'LockedUntil', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Users].[LastLoginAtUtc]', N'LastLoginAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Users].[DeletionRequestedAtUtc]', N'DeletionRequestedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Users].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Users].[AnonymisedAtUtc]', N'AnonymisedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserRoles].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserRoles].[RevokedAtUtc]', N'RevokedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserRoles].[GrantedAtUtc]', N'GrantedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[UserRoles].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[TermsAcceptances].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[TermsAcceptances].[AcceptedAtUtc]', N'AcceptedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[StaffPermissions].[RevokedAtUtc]', N'RevokedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[StaffPermissions].[GrantedAtUtc]', N'GrantedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[StaffPermissions].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[StaffPasswordLinks].[UsedAtUtc]', N'UsedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[StaffPasswordLinks].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[StaffPasswordLinks].[ExpiresAtUtc]', N'ExpiresAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[StaffPasswordLinks].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[cat].[Services].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[cat].[Services].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[cat].[ServiceCategories].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[cat].[ServiceCategories].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[RefreshTokens].[UsedAtUtc]', N'UsedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[RefreshTokens].[RevokedAtUtc]', N'RevokedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[RefreshTokens].[ExpiresAtUtc]', N'ExpiresAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[RefreshTokens].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Provinces].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Provinces].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderServices].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderServices].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderServiceAreas].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderServiceAreas].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[Providers].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[Providers].[ReapplyAllowedAfterUtc]', N'ReapplyAllowedAfter', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[Providers].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[Providers].[ApprovedAtUtc]', N'ApprovedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderBadges].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderBadges].[RevokedAtUtc]', N'RevokedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderBadges].[GrantedAtUtc]', N'GrantedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderBadges].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderApplications].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderApplications].[SubmittedAtUtc]', N'SubmittedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderApplications].[ReviewedAtUtc]', N'ReviewedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderApplications].[ReviewStartedAtUtc]', N'ReviewStartedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderApplications].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ProviderApplications].[IX_ProviderApplications_Status_SubmittedAtUtc]', N'IX_ProviderApplications_Status_SubmittedAt', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Permissions].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[Permissions].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[OtpRequests].[InvalidatedAtUtc]', N'InvalidatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[OtpRequests].[ExpiresAtUtc]', N'ExpiresAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[OtpRequests].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[OtpRequests].[ConsumedAtUtc]', N'ConsumedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[OtpRequests].[IX_OtpRequests_PhoneNumber_Purpose_CreatedAtUtc]', N'IX_OtpRequests_PhoneNumber_Purpose_CreatedAt', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[NotificationPreferences].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[NotificationPreferences].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Municipalities].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Municipalities].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[KycDocuments].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[KycDocuments].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[IdempotencyRecords].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[IdempotencyRecords].[ExpiresAtUtc]', N'ExpiresAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[IdempotencyRecords].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[IdempotencyRecords].[IX_IdempotencyRecords_ExpiresAtUtc]', N'IX_IdempotencyRecords_ExpiresAt', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[fil].[Files].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[fil].[Files].[RetentionUntilUtc]', N'RetentionUntil', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[fil].[Files].[DeletedAtUtc]', N'DeletedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[fil].[Files].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Districts].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[geo].[Districts].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[DeviceTokens].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[DeviceTokens].[LastSeenAtUtc]', N'LastSeenAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[DeviceTokens].[DisabledAtUtc]', N'DisabledAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[idn].[DeviceTokens].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[CompanyProfiles].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[CompanyProfiles].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[CompanyMembers].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[CompanyMembers].[JoinedAtUtc]', N'JoinedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[CompanyMembers].[DeactivatedAtUtc]', N'DeactivatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[CompanyMembers].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[cat].[CommissionRules].[EffectiveToUtc]', N'EffectiveTo', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[cat].[CommissionRules].[EffectiveFromUtc]', N'EffectiveFrom', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[cat].[CommissionRules].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[AvailabilityRules].[UpdatedAtUtc]', N'UpdatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[AvailabilityRules].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[AuditLogs].[OccurredAtUtc]', N'OccurredAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[AuditLogs].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[AuditLogs].[IX_AuditLogs_EntityType_EntityId_OccurredAtUtc]', N'IX_AuditLogs_EntityType_EntityId_OccurredAt', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[AuditLogs].[IX_AuditLogs_ActorUserId_OccurredAtUtc]', N'IX_AuditLogs_ActorUserId_OccurredAt', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[ops].[AuditLogs].[IX_AuditLogs_Action_OccurredAtUtc]', N'IX_AuditLogs_Action_OccurredAt', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ApplicationChecks].[CreatedAtUtc]', N'CreatedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC sp_rename N'[prv].[ApplicationChecks].[CheckedAtUtc]', N'CheckedAt', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var sysname;
    SELECT @var = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[WorkerProfiles]') AND [c].[name] = N'CreatedAt');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [prv].[WorkerProfiles] DROP CONSTRAINT [' + @var + '];');
    ALTER TABLE [prv].[WorkerProfiles] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[geo].[Wards]') AND [c].[name] = N'CreatedAt');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [geo].[Wards] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [geo].[Wards] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var2 sysname;
    SELECT @var2 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[UserSessions]') AND [c].[name] = N'CreatedAt');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [idn].[UserSessions] DROP CONSTRAINT [' + @var2 + '];');
    ALTER TABLE [idn].[UserSessions] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var3 sysname;
    SELECT @var3 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[Users]') AND [c].[name] = N'CreatedAt');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [idn].[Users] DROP CONSTRAINT [' + @var3 + '];');
    ALTER TABLE [idn].[Users] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var4 sysname;
    SELECT @var4 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[UserRoles]') AND [c].[name] = N'CreatedAt');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [idn].[UserRoles] DROP CONSTRAINT [' + @var4 + '];');
    ALTER TABLE [idn].[UserRoles] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var5 sysname;
    SELECT @var5 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[TermsAcceptances]') AND [c].[name] = N'CreatedAt');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [idn].[TermsAcceptances] DROP CONSTRAINT [' + @var5 + '];');
    ALTER TABLE [idn].[TermsAcceptances] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var6 sysname;
    SELECT @var6 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[StaffPermissions]') AND [c].[name] = N'CreatedAt');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [idn].[StaffPermissions] DROP CONSTRAINT [' + @var6 + '];');
    ALTER TABLE [idn].[StaffPermissions] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var7 sysname;
    SELECT @var7 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[StaffPasswordLinks]') AND [c].[name] = N'CreatedAt');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [idn].[StaffPasswordLinks] DROP CONSTRAINT [' + @var7 + '];');
    ALTER TABLE [idn].[StaffPasswordLinks] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var8 sysname;
    SELECT @var8 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[cat].[Services]') AND [c].[name] = N'CreatedAt');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [cat].[Services] DROP CONSTRAINT [' + @var8 + '];');
    ALTER TABLE [cat].[Services] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var9 sysname;
    SELECT @var9 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[cat].[ServiceCategories]') AND [c].[name] = N'CreatedAt');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [cat].[ServiceCategories] DROP CONSTRAINT [' + @var9 + '];');
    ALTER TABLE [cat].[ServiceCategories] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var10 sysname;
    SELECT @var10 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[RefreshTokens]') AND [c].[name] = N'CreatedAt');
    IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [idn].[RefreshTokens] DROP CONSTRAINT [' + @var10 + '];');
    ALTER TABLE [idn].[RefreshTokens] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var11 sysname;
    SELECT @var11 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[geo].[Provinces]') AND [c].[name] = N'CreatedAt');
    IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [geo].[Provinces] DROP CONSTRAINT [' + @var11 + '];');
    ALTER TABLE [geo].[Provinces] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var12 sysname;
    SELECT @var12 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[ProviderServices]') AND [c].[name] = N'CreatedAt');
    IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [prv].[ProviderServices] DROP CONSTRAINT [' + @var12 + '];');
    ALTER TABLE [prv].[ProviderServices] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var13 sysname;
    SELECT @var13 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[ProviderServiceAreas]') AND [c].[name] = N'CreatedAt');
    IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [prv].[ProviderServiceAreas] DROP CONSTRAINT [' + @var13 + '];');
    ALTER TABLE [prv].[ProviderServiceAreas] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    ALTER TABLE [prv].[ProviderServiceAreas] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var14 sysname;
    SELECT @var14 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[Providers]') AND [c].[name] = N'CreatedAt');
    IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [prv].[Providers] DROP CONSTRAINT [' + @var14 + '];');
    ALTER TABLE [prv].[Providers] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var15 sysname;
    SELECT @var15 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[ProviderBadges]') AND [c].[name] = N'CreatedAt');
    IF @var15 IS NOT NULL EXEC(N'ALTER TABLE [prv].[ProviderBadges] DROP CONSTRAINT [' + @var15 + '];');
    ALTER TABLE [prv].[ProviderBadges] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var16 sysname;
    SELECT @var16 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[ProviderApplications]') AND [c].[name] = N'CreatedAt');
    IF @var16 IS NOT NULL EXEC(N'ALTER TABLE [prv].[ProviderApplications] DROP CONSTRAINT [' + @var16 + '];');
    ALTER TABLE [prv].[ProviderApplications] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var17 sysname;
    SELECT @var17 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[Permissions]') AND [c].[name] = N'CreatedAt');
    IF @var17 IS NOT NULL EXEC(N'ALTER TABLE [idn].[Permissions] DROP CONSTRAINT [' + @var17 + '];');
    ALTER TABLE [idn].[Permissions] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var18 sysname;
    SELECT @var18 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[OtpRequests]') AND [c].[name] = N'CreatedAt');
    IF @var18 IS NOT NULL EXEC(N'ALTER TABLE [idn].[OtpRequests] DROP CONSTRAINT [' + @var18 + '];');
    ALTER TABLE [idn].[OtpRequests] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var19 sysname;
    SELECT @var19 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[NotificationPreferences]') AND [c].[name] = N'CreatedAt');
    IF @var19 IS NOT NULL EXEC(N'ALTER TABLE [idn].[NotificationPreferences] DROP CONSTRAINT [' + @var19 + '];');
    ALTER TABLE [idn].[NotificationPreferences] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var20 sysname;
    SELECT @var20 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[geo].[Municipalities]') AND [c].[name] = N'CreatedAt');
    IF @var20 IS NOT NULL EXEC(N'ALTER TABLE [geo].[Municipalities] DROP CONSTRAINT [' + @var20 + '];');
    ALTER TABLE [geo].[Municipalities] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var21 sysname;
    SELECT @var21 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[KycDocuments]') AND [c].[name] = N'CreatedAt');
    IF @var21 IS NOT NULL EXEC(N'ALTER TABLE [prv].[KycDocuments] DROP CONSTRAINT [' + @var21 + '];');
    ALTER TABLE [prv].[KycDocuments] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    ALTER TABLE [prv].[KycDocuments] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var22 sysname;
    SELECT @var22 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ops].[IdempotencyRecords]') AND [c].[name] = N'CreatedAt');
    IF @var22 IS NOT NULL EXEC(N'ALTER TABLE [ops].[IdempotencyRecords] DROP CONSTRAINT [' + @var22 + '];');
    ALTER TABLE [ops].[IdempotencyRecords] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var23 sysname;
    SELECT @var23 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[fil].[Files]') AND [c].[name] = N'CreatedAt');
    IF @var23 IS NOT NULL EXEC(N'ALTER TABLE [fil].[Files] DROP CONSTRAINT [' + @var23 + '];');
    ALTER TABLE [fil].[Files] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var24 sysname;
    SELECT @var24 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[geo].[Districts]') AND [c].[name] = N'CreatedAt');
    IF @var24 IS NOT NULL EXEC(N'ALTER TABLE [geo].[Districts] DROP CONSTRAINT [' + @var24 + '];');
    ALTER TABLE [geo].[Districts] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var25 sysname;
    SELECT @var25 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[idn].[DeviceTokens]') AND [c].[name] = N'CreatedAt');
    IF @var25 IS NOT NULL EXEC(N'ALTER TABLE [idn].[DeviceTokens] DROP CONSTRAINT [' + @var25 + '];');
    ALTER TABLE [idn].[DeviceTokens] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var26 sysname;
    SELECT @var26 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[CompanyProfiles]') AND [c].[name] = N'CreatedAt');
    IF @var26 IS NOT NULL EXEC(N'ALTER TABLE [prv].[CompanyProfiles] DROP CONSTRAINT [' + @var26 + '];');
    ALTER TABLE [prv].[CompanyProfiles] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var27 sysname;
    SELECT @var27 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[CompanyMembers]') AND [c].[name] = N'CreatedAt');
    IF @var27 IS NOT NULL EXEC(N'ALTER TABLE [prv].[CompanyMembers] DROP CONSTRAINT [' + @var27 + '];');
    ALTER TABLE [prv].[CompanyMembers] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var28 sysname;
    SELECT @var28 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[cat].[CommissionRules]') AND [c].[name] = N'CreatedAt');
    IF @var28 IS NOT NULL EXEC(N'ALTER TABLE [cat].[CommissionRules] DROP CONSTRAINT [' + @var28 + '];');
    ALTER TABLE [cat].[CommissionRules] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var29 sysname;
    SELECT @var29 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[AvailabilityRules]') AND [c].[name] = N'CreatedAt');
    IF @var29 IS NOT NULL EXEC(N'ALTER TABLE [prv].[AvailabilityRules] DROP CONSTRAINT [' + @var29 + '];');
    ALTER TABLE [prv].[AvailabilityRules] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    ALTER TABLE [prv].[AvailabilityRules] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var30 sysname;
    SELECT @var30 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ops].[AuditLogs]') AND [c].[name] = N'CreatedAt');
    IF @var30 IS NOT NULL EXEC(N'ALTER TABLE [ops].[AuditLogs] DROP CONSTRAINT [' + @var30 + '];');
    ALTER TABLE [ops].[AuditLogs] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    DECLARE @var31 sysname;
    SELECT @var31 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[prv].[ApplicationChecks]') AND [c].[name] = N'CreatedAt');
    IF @var31 IS NOT NULL EXEC(N'ALTER TABLE [prv].[ApplicationChecks] DROP CONSTRAINT [' + @var31 + '];');
    ALTER TABLE [prv].[ApplicationChecks] ADD DEFAULT (DATEADD(MINUTE, 345, SYSUTCDATETIME())) FOR [CreatedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(1 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(2 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(3 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(4 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(5 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(6 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(7 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(8 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(9 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(10 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(11 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(12 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(13 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(14 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(15 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(16 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(17 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(18 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(19 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(20 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(21 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(22 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(23 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(24 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [idn].[Permissions] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = CAST(25 AS smallint);
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [cat].[ServiceCategories] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [cat].[ServiceCategories] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [cat].[ServiceCategories] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = 3;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [cat].[ServiceCategories] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = 4;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [cat].[ServiceCategories] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'UPDATE [cat].[ServiceCategories] SET [CreatedAt] = ''2026-12-01T05:45:00.000''
    WHERE [Id] = 6;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_StaffPermissions_UserId_PermissionId_Active] ON [idn].[StaffPermissions] ([UserId], [PermissionId]) WHERE [RevokedAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    CREATE INDEX [IX_ProviderServiceAreas_WardId] ON [prv].[ProviderServiceAreas] ([WardId]) INCLUDE ([ProviderId], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ProviderBadges_Current] ON [prv].[ProviderBadges] ([ProviderId], [Badge], [CategoryId]) WHERE [RevokedAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_CommissionRules_CategoryId_Current] ON [cat].[CommissionRules] ([CategoryId]) WHERE [EffectiveTo] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_StaffPermissions_AppendOnly] ON [idn].[StaffPermissions] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.StaffPermissions is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([PermissionId]) OR UPDATE([GrantedByUserId]) OR UPDATE([GrantedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.StaffPermissions is append-only: only RevokedByUserId, RevokedAt can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_OtpRequests_AppendOnly] ON [idn].[OtpRequests] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.OtpRequests is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([PhoneNumber]) OR UPDATE([UserId]) OR UPDATE([Purpose]) OR UPDATE([CodeHash]) OR UPDATE([ExpiresAt]) OR UPDATE([MaxAttempts]) OR UPDATE([RequestIp]) OR UPDATE([DeviceId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.OtpRequests is append-only: only AttemptCount, ConsumedAt, InvalidatedAt can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_RefreshTokens_AppendOnly] ON [idn].[RefreshTokens] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.RefreshTokens is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([SessionId]) OR UPDATE([UserId]) OR UPDATE([TokenHash]) OR UPDATE([FamilyId]) OR UPDATE([ExpiresAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.RefreshTokens is append-only: only UsedAt, ReplacedByTokenId, RevokedAt can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [idn].[TR_TermsAcceptances_AppendOnly] ON [idn].[TermsAcceptances] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''idn.TermsAcceptances is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([DocumentType]) OR UPDATE([DocumentVersion]) OR UPDATE([AgeConfirmed18]) OR UPDATE([AcceptedAt]) OR UPDATE([IpAddress]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''idn.TermsAcceptances is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [cat].[TR_CommissionRules_AppendOnly] ON [cat].[CommissionRules] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''cat.CommissionRules is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([CategoryId]) OR UPDATE([CommissionPercent]) OR UPDATE([EffectiveFrom]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''cat.CommissionRules is append-only: only EffectiveTo can change.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [prv].[TR_ApplicationChecks_AppendOnly] ON [prv].[ApplicationChecks] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''prv.ApplicationChecks is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([ApplicationId]) OR UPDATE([CheckCode]) OR UPDATE([Passed]) OR UPDATE([CheckedByUserId]) OR UPDATE([CheckedAt]) OR UPDATE([Note]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''prv.ApplicationChecks is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    EXEC(N'
    CREATE TRIGGER [ops].[TR_AuditLogs_AppendOnly] ON [ops].[AuditLogs] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted)
            THROW 51000, ''ops.AuditLogs is append-only: rows cannot be deleted.'', 1;
        IF UPDATE([Id]) OR UPDATE([OccurredAt]) OR UPDATE([ActorUserId]) OR UPDATE([ActorRole]) OR UPDATE([Action]) OR UPDATE([EntityType]) OR UPDATE([EntityId]) OR UPDATE([BeforeJson]) OR UPDATE([AfterJson]) OR UPDATE([ReasonCodeId]) OR UPDATE([Note]) OR UPDATE([IpAddress]) OR UPDATE([CorrelationId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
            THROW 51001, ''ops.AuditLogs is append-only: rows cannot be changed.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201065315_NepalTimeAndKeepHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201065315_NepalTimeAndKeepHistory', N'9.0.15');
END;

COMMIT;
GO

