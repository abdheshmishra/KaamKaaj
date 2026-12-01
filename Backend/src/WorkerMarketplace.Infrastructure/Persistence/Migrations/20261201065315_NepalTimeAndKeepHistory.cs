using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkerMarketplace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NepalTimeAndKeepHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // D-048 step 1: the old append-only triggers name the old ...Utc columns; remove them before the renames.
            foreach (var trigger in new[]
                     {
                         "[idn].[TR_StaffPermissions_AppendOnly]", "[idn].[TR_OtpRequests_AppendOnly]", "[idn].[TR_RefreshTokens_AppendOnly]",
                         "[idn].[TR_TermsAcceptances_AppendOnly]", "[cat].[TR_CommissionRules_AppendOnly]",
                         "[prv].[TR_ApplicationChecks_AppendOnly]", "[ops].[TR_AuditLogs_AppendOnly]",
                     })
            {
                migrationBuilder.Sql("DROP TRIGGER IF EXISTS " + trigger + ";");
            }

            // D-048 step 2: existing stored times become Nepal time (UTC + 5:45). Every datetime2(3) column in our schemas;
            // SQL Server's own history-period columns (datetime2(7)) and history tables are left as they are (UTC).
            migrationBuilder.Sql(@"
DECLARE @sql nvarchar(max) = N'';
SELECT @sql = @sql + N'UPDATE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' SET ' + QUOTENAME(c.name)
    + N' = DATEADD(MINUTE, 345, ' + QUOTENAME(c.name) + N') WHERE ' + QUOTENAME(c.name) + N' IS NOT NULL;' + CHAR(10)
FROM sys.columns c
JOIN sys.tables t ON t.object_id = c.object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.types ty ON ty.user_type_id = c.user_type_id
WHERE s.name IN (N'idn', N'geo', N'fil', N'cat', N'prv', N'ops')
  AND ty.name = N'datetime2' AND c.scale = 3 AND t.temporal_type <> 1 AND c.generated_always_type = 0;
EXEC sp_executesql @sql;");

            migrationBuilder.DropIndex(
                name: "UX_StaffPermissions_UserId_PermissionId_Active",
                schema: "idn",
                table: "StaffPermissions");

            migrationBuilder.DropIndex(
                name: "IX_ProviderServiceAreas_WardId",
                schema: "prv",
                table: "ProviderServiceAreas");

            migrationBuilder.DropIndex(
                name: "UX_ProviderBadges_Current",
                schema: "prv",
                table: "ProviderBadges");

            migrationBuilder.DropIndex(
                name: "UX_CommissionRules_CategoryId_Current",
                schema: "cat",
                table: "CommissionRules");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "IdVerifiedAtUtc",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "IdVerifiedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "geo",
                table: "Wards",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Wards",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "idn",
                table: "UserSessions",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "RevokedAtUtc",
                schema: "idn",
                table: "UserSessions",
                newName: "RevokedAt");

            migrationBuilder.RenameColumn(
                name: "LastSeenAtUtc",
                schema: "idn",
                table: "UserSessions",
                newName: "LastSeenAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "UserSessions",
                newName: "CreatedAt");

            migrationBuilder.RenameIndex(
                name: "IX_UserSessions_UserId_RevokedAtUtc",
                schema: "idn",
                table: "UserSessions",
                newName: "IX_UserSessions_UserId_RevokedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "idn",
                table: "Users",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "PhoneVerifiedAtUtc",
                schema: "idn",
                table: "Users",
                newName: "PhoneVerifiedAt");

            migrationBuilder.RenameColumn(
                name: "LockedUntilUtc",
                schema: "idn",
                table: "Users",
                newName: "LockedUntil");

            migrationBuilder.RenameColumn(
                name: "LastLoginAtUtc",
                schema: "idn",
                table: "Users",
                newName: "LastLoginAt");

            migrationBuilder.RenameColumn(
                name: "DeletionRequestedAtUtc",
                schema: "idn",
                table: "Users",
                newName: "DeletionRequestedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "Users",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "AnonymisedAtUtc",
                schema: "idn",
                table: "Users",
                newName: "AnonymisedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "idn",
                table: "UserRoles",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "RevokedAtUtc",
                schema: "idn",
                table: "UserRoles",
                newName: "RevokedAt");

            migrationBuilder.RenameColumn(
                name: "GrantedAtUtc",
                schema: "idn",
                table: "UserRoles",
                newName: "GrantedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "UserRoles",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "TermsAcceptances",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "AcceptedAtUtc",
                schema: "idn",
                table: "TermsAcceptances",
                newName: "AcceptedAt");

            migrationBuilder.RenameColumn(
                name: "RevokedAtUtc",
                schema: "idn",
                table: "StaffPermissions",
                newName: "RevokedAt");

            migrationBuilder.RenameColumn(
                name: "GrantedAtUtc",
                schema: "idn",
                table: "StaffPermissions",
                newName: "GrantedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "StaffPermissions",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UsedAtUtc",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "UsedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "ExpiresAtUtc",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "ExpiresAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "cat",
                table: "Services",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "cat",
                table: "Services",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "cat",
                table: "ServiceCategories",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "cat",
                table: "ServiceCategories",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UsedAtUtc",
                schema: "idn",
                table: "RefreshTokens",
                newName: "UsedAt");

            migrationBuilder.RenameColumn(
                name: "RevokedAtUtc",
                schema: "idn",
                table: "RefreshTokens",
                newName: "RevokedAt");

            migrationBuilder.RenameColumn(
                name: "ExpiresAtUtc",
                schema: "idn",
                table: "RefreshTokens",
                newName: "ExpiresAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "RefreshTokens",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "geo",
                table: "Provinces",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Provinces",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "ProviderServices",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderServices",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "ProviderServiceAreas",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderServiceAreas",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "Providers",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "ReapplyAllowedAfterUtc",
                schema: "prv",
                table: "Providers",
                newName: "ReapplyAllowedAfter");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "Providers",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "ApprovedAtUtc",
                schema: "prv",
                table: "Providers",
                newName: "ApprovedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "ProviderBadges",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "RevokedAtUtc",
                schema: "prv",
                table: "ProviderBadges",
                newName: "RevokedAt");

            migrationBuilder.RenameColumn(
                name: "GrantedAtUtc",
                schema: "prv",
                table: "ProviderBadges",
                newName: "GrantedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderBadges",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "SubmittedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                newName: "SubmittedAt");

            migrationBuilder.RenameColumn(
                name: "ReviewedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                newName: "ReviewedAt");

            migrationBuilder.RenameColumn(
                name: "ReviewStartedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                newName: "ReviewStartedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                newName: "CreatedAt");

            migrationBuilder.RenameIndex(
                name: "IX_ProviderApplications_Status_SubmittedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                newName: "IX_ProviderApplications_Status_SubmittedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "idn",
                table: "Permissions",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "Permissions",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "InvalidatedAtUtc",
                schema: "idn",
                table: "OtpRequests",
                newName: "InvalidatedAt");

            migrationBuilder.RenameColumn(
                name: "ExpiresAtUtc",
                schema: "idn",
                table: "OtpRequests",
                newName: "ExpiresAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "OtpRequests",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "ConsumedAtUtc",
                schema: "idn",
                table: "OtpRequests",
                newName: "ConsumedAt");

            migrationBuilder.RenameIndex(
                name: "IX_OtpRequests_PhoneNumber_Purpose_CreatedAtUtc",
                schema: "idn",
                table: "OtpRequests",
                newName: "IX_OtpRequests_PhoneNumber_Purpose_CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "idn",
                table: "NotificationPreferences",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "NotificationPreferences",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "geo",
                table: "Municipalities",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Municipalities",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "KycDocuments",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "KycDocuments",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "ExpiresAtUtc",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "ExpiresAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "CreatedAt");

            migrationBuilder.RenameIndex(
                name: "IX_IdempotencyRecords_ExpiresAtUtc",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "IX_IdempotencyRecords_ExpiresAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "fil",
                table: "Files",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "RetentionUntilUtc",
                schema: "fil",
                table: "Files",
                newName: "RetentionUntil");

            migrationBuilder.RenameColumn(
                name: "DeletedAtUtc",
                schema: "fil",
                table: "Files",
                newName: "DeletedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "fil",
                table: "Files",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "geo",
                table: "Districts",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Districts",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "idn",
                table: "DeviceTokens",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "LastSeenAtUtc",
                schema: "idn",
                table: "DeviceTokens",
                newName: "LastSeenAt");

            migrationBuilder.RenameColumn(
                name: "DisabledAtUtc",
                schema: "idn",
                table: "DeviceTokens",
                newName: "DisabledAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "DeviceTokens",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "CompanyProfiles",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "CompanyProfiles",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "CompanyMembers",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "JoinedAtUtc",
                schema: "prv",
                table: "CompanyMembers",
                newName: "JoinedAt");

            migrationBuilder.RenameColumn(
                name: "DeactivatedAtUtc",
                schema: "prv",
                table: "CompanyMembers",
                newName: "DeactivatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "CompanyMembers",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "EffectiveToUtc",
                schema: "cat",
                table: "CommissionRules",
                newName: "EffectiveTo");

            migrationBuilder.RenameColumn(
                name: "EffectiveFromUtc",
                schema: "cat",
                table: "CommissionRules",
                newName: "EffectiveFrom");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "cat",
                table: "CommissionRules",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "UpdatedAtUtc",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "OccurredAtUtc",
                schema: "ops",
                table: "AuditLogs",
                newName: "OccurredAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "ops",
                table: "AuditLogs",
                newName: "CreatedAt");

            migrationBuilder.RenameIndex(
                name: "IX_AuditLogs_EntityType_EntityId_OccurredAtUtc",
                schema: "ops",
                table: "AuditLogs",
                newName: "IX_AuditLogs_EntityType_EntityId_OccurredAt");

            migrationBuilder.RenameIndex(
                name: "IX_AuditLogs_ActorUserId_OccurredAtUtc",
                schema: "ops",
                table: "AuditLogs",
                newName: "IX_AuditLogs_ActorUserId_OccurredAt");

            migrationBuilder.RenameIndex(
                name: "IX_AuditLogs_Action_OccurredAtUtc",
                schema: "ops",
                table: "AuditLogs",
                newName: "IX_AuditLogs_Action_OccurredAt");

            migrationBuilder.RenameColumn(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ApplicationChecks",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "CheckedAtUtc",
                schema: "prv",
                table: "ApplicationChecks",
                newName: "CheckedAt");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "WorkerProfiles",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "geo",
                table: "Wards",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "UserSessions",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "Users",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "UserRoles",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "TermsAcceptances",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "StaffPermissions",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "StaffPasswordLinks",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "cat",
                table: "Services",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "cat",
                table: "ServiceCategories",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "RefreshTokens",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "geo",
                table: "Provinces",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderServices",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderServiceAreas",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "prv",
                table: "ProviderServiceAreas",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "Providers",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderBadges",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderApplications",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "Permissions",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "OtpRequests",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "NotificationPreferences",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "geo",
                table: "Municipalities",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "KycDocuments",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "prv",
                table: "KycDocuments",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "ops",
                table: "IdempotencyRecords",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "fil",
                table: "Files",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "geo",
                table: "Districts",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "idn",
                table: "DeviceTokens",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "CompanyProfiles",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "CompanyMembers",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "cat",
                table: "CommissionRules",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "AvailabilityRules",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "prv",
                table: "AvailabilityRules",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "ops",
                table: "AuditLogs",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                schema: "prv",
                table: "ApplicationChecks",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)1,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)2,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)3,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)4,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)5,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)6,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)7,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)8,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)9,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)10,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)11,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)12,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)13,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)14,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)15,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)16,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)17,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)18,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)19,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)20,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)21,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)22,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)23,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)24,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)25,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 3,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 4,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 5,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 6,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 1, 5, 45, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "UX_StaffPermissions_UserId_PermissionId_Active",
                schema: "idn",
                table: "StaffPermissions",
                columns: new[] { "UserId", "PermissionId" },
                unique: true,
                filter: "[RevokedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderServiceAreas_WardId",
                schema: "prv",
                table: "ProviderServiceAreas",
                column: "WardId")
                .Annotation("SqlServer:Include", new[] { "ProviderId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_ProviderBadges_Current",
                schema: "prv",
                table: "ProviderBadges",
                columns: new[] { "ProviderId", "Badge", "CategoryId" },
                unique: true,
                filter: "[RevokedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_CommissionRules_CategoryId_Current",
                schema: "cat",
                table: "CommissionRules",
                column: "CategoryId",
                unique: true,
                filter: "[EffectiveTo] IS NULL");

            // Append-only tables: a trigger rejects DELETE and changes to protected columns (DATABASE_SCHEMA §1).
            // Frozen SQL text (wrapped in EXEC so the idempotent script is valid); never edit after applying.
            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_StaffPermissions_AppendOnly] ON [idn].[StaffPermissions] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.StaffPermissions is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([PermissionId]) OR UPDATE([GrantedByUserId]) OR UPDATE([GrantedAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.StaffPermissions is append-only: only RevokedByUserId, RevokedAt can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_OtpRequests_AppendOnly] ON [idn].[OtpRequests] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.OtpRequests is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([PhoneNumber]) OR UPDATE([UserId]) OR UPDATE([Purpose]) OR UPDATE([CodeHash]) OR UPDATE([ExpiresAt]) OR UPDATE([MaxAttempts]) OR UPDATE([RequestIp]) OR UPDATE([DeviceId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.OtpRequests is append-only: only AttemptCount, ConsumedAt, InvalidatedAt can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_RefreshTokens_AppendOnly] ON [idn].[RefreshTokens] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.RefreshTokens is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([SessionId]) OR UPDATE([UserId]) OR UPDATE([TokenHash]) OR UPDATE([FamilyId]) OR UPDATE([ExpiresAt]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.RefreshTokens is append-only: only UsedAt, ReplacedByTokenId, RevokedAt can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [idn].[TR_TermsAcceptances_AppendOnly] ON [idn].[TermsAcceptances] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''idn.TermsAcceptances is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([UserId]) OR UPDATE([DocumentType]) OR UPDATE([DocumentVersion]) OR UPDATE([AgeConfirmed18]) OR UPDATE([AcceptedAt]) OR UPDATE([IpAddress]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''idn.TermsAcceptances is append-only: rows cannot be changed.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [cat].[TR_CommissionRules_AppendOnly] ON [cat].[CommissionRules] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''cat.CommissionRules is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([CategoryId]) OR UPDATE([CommissionPercent]) OR UPDATE([EffectiveFrom]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''cat.CommissionRules is append-only: only EffectiveTo can change.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [prv].[TR_ApplicationChecks_AppendOnly] ON [prv].[ApplicationChecks] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''prv.ApplicationChecks is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([ApplicationId]) OR UPDATE([CheckCode]) OR UPDATE([Passed]) OR UPDATE([CheckedByUserId]) OR UPDATE([CheckedAt]) OR UPDATE([Note]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''prv.ApplicationChecks is append-only: rows cannot be changed.'', 1;
END')");

            migrationBuilder.Sql(@"EXEC(N'
CREATE TRIGGER [ops].[TR_AuditLogs_AppendOnly] ON [ops].[AuditLogs] AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF NOT EXISTS (SELECT 1 FROM inserted)
        THROW 51000, ''ops.AuditLogs is append-only: rows cannot be deleted.'', 1;
    IF UPDATE([Id]) OR UPDATE([OccurredAt]) OR UPDATE([ActorUserId]) OR UPDATE([ActorRole]) OR UPDATE([Action]) OR UPDATE([EntityType]) OR UPDATE([EntityId]) OR UPDATE([BeforeJson]) OR UPDATE([AfterJson]) OR UPDATE([ReasonCodeId]) OR UPDATE([Note]) OR UPDATE([IpAddress]) OR UPDATE([CorrelationId]) OR UPDATE([CreatedAt]) OR UPDATE([CreatedByUserId])
        THROW 51001, ''ops.AuditLogs is append-only: rows cannot be changed.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_StaffPermissions_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_OtpRequests_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_RefreshTokens_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [idn].[TR_TermsAcceptances_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [cat].[TR_CommissionRules_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [prv].[TR_ApplicationChecks_AppendOnly];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [ops].[TR_AuditLogs_AppendOnly];");

            migrationBuilder.DropIndex(
                name: "UX_StaffPermissions_UserId_PermissionId_Active",
                schema: "idn",
                table: "StaffPermissions");

            migrationBuilder.DropIndex(
                name: "IX_ProviderServiceAreas_WardId",
                schema: "prv",
                table: "ProviderServiceAreas");

            migrationBuilder.DropIndex(
                name: "UX_ProviderBadges_Current",
                schema: "prv",
                table: "ProviderBadges");

            migrationBuilder.DropIndex(
                name: "UX_CommissionRules_CategoryId_Current",
                schema: "cat",
                table: "CommissionRules");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "prv",
                table: "ProviderServiceAreas");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "prv",
                table: "KycDocuments");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "prv",
                table: "AvailabilityRules");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "IdVerifiedAt",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "IdVerifiedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "WorkerProfiles",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "geo",
                table: "Wards",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "geo",
                table: "Wards",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "idn",
                table: "UserSessions",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "RevokedAt",
                schema: "idn",
                table: "UserSessions",
                newName: "RevokedAtUtc");

            migrationBuilder.RenameColumn(
                name: "LastSeenAt",
                schema: "idn",
                table: "UserSessions",
                newName: "LastSeenAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "UserSessions",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameIndex(
                name: "IX_UserSessions_UserId_RevokedAt",
                schema: "idn",
                table: "UserSessions",
                newName: "IX_UserSessions_UserId_RevokedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "idn",
                table: "Users",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "PhoneVerifiedAt",
                schema: "idn",
                table: "Users",
                newName: "PhoneVerifiedAtUtc");

            migrationBuilder.RenameColumn(
                name: "LockedUntil",
                schema: "idn",
                table: "Users",
                newName: "LockedUntilUtc");

            migrationBuilder.RenameColumn(
                name: "LastLoginAt",
                schema: "idn",
                table: "Users",
                newName: "LastLoginAtUtc");

            migrationBuilder.RenameColumn(
                name: "DeletionRequestedAt",
                schema: "idn",
                table: "Users",
                newName: "DeletionRequestedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "Users",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "AnonymisedAt",
                schema: "idn",
                table: "Users",
                newName: "AnonymisedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "idn",
                table: "UserRoles",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "RevokedAt",
                schema: "idn",
                table: "UserRoles",
                newName: "RevokedAtUtc");

            migrationBuilder.RenameColumn(
                name: "GrantedAt",
                schema: "idn",
                table: "UserRoles",
                newName: "GrantedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "UserRoles",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "TermsAcceptances",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "AcceptedAt",
                schema: "idn",
                table: "TermsAcceptances",
                newName: "AcceptedAtUtc");

            migrationBuilder.RenameColumn(
                name: "RevokedAt",
                schema: "idn",
                table: "StaffPermissions",
                newName: "RevokedAtUtc");

            migrationBuilder.RenameColumn(
                name: "GrantedAt",
                schema: "idn",
                table: "StaffPermissions",
                newName: "GrantedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "StaffPermissions",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UsedAt",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "UsedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ExpiresAt",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "ExpiresAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "StaffPasswordLinks",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "cat",
                table: "Services",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "cat",
                table: "Services",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "cat",
                table: "ServiceCategories",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "cat",
                table: "ServiceCategories",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UsedAt",
                schema: "idn",
                table: "RefreshTokens",
                newName: "UsedAtUtc");

            migrationBuilder.RenameColumn(
                name: "RevokedAt",
                schema: "idn",
                table: "RefreshTokens",
                newName: "RevokedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ExpiresAt",
                schema: "idn",
                table: "RefreshTokens",
                newName: "ExpiresAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "RefreshTokens",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "geo",
                table: "Provinces",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "geo",
                table: "Provinces",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "ProviderServices",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderServices",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "ProviderServiceAreas",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderServiceAreas",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "Providers",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ReapplyAllowedAfter",
                schema: "prv",
                table: "Providers",
                newName: "ReapplyAllowedAfterUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "Providers",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ApprovedAt",
                schema: "prv",
                table: "Providers",
                newName: "ApprovedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "ProviderBadges",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "RevokedAt",
                schema: "prv",
                table: "ProviderBadges",
                newName: "RevokedAtUtc");

            migrationBuilder.RenameColumn(
                name: "GrantedAt",
                schema: "prv",
                table: "ProviderBadges",
                newName: "GrantedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderBadges",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "ProviderApplications",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "SubmittedAt",
                schema: "prv",
                table: "ProviderApplications",
                newName: "SubmittedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ReviewedAt",
                schema: "prv",
                table: "ProviderApplications",
                newName: "ReviewedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ReviewStartedAt",
                schema: "prv",
                table: "ProviderApplications",
                newName: "ReviewStartedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "ProviderApplications",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameIndex(
                name: "IX_ProviderApplications_Status_SubmittedAt",
                schema: "prv",
                table: "ProviderApplications",
                newName: "IX_ProviderApplications_Status_SubmittedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "idn",
                table: "Permissions",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "Permissions",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "InvalidatedAt",
                schema: "idn",
                table: "OtpRequests",
                newName: "InvalidatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ExpiresAt",
                schema: "idn",
                table: "OtpRequests",
                newName: "ExpiresAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "OtpRequests",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ConsumedAt",
                schema: "idn",
                table: "OtpRequests",
                newName: "ConsumedAtUtc");

            migrationBuilder.RenameIndex(
                name: "IX_OtpRequests_PhoneNumber_Purpose_CreatedAt",
                schema: "idn",
                table: "OtpRequests",
                newName: "IX_OtpRequests_PhoneNumber_Purpose_CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "idn",
                table: "NotificationPreferences",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "NotificationPreferences",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "geo",
                table: "Municipalities",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "geo",
                table: "Municipalities",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "KycDocuments",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "KycDocuments",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "ExpiresAt",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "ExpiresAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameIndex(
                name: "IX_IdempotencyRecords_ExpiresAt",
                schema: "ops",
                table: "IdempotencyRecords",
                newName: "IX_IdempotencyRecords_ExpiresAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "fil",
                table: "Files",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "RetentionUntil",
                schema: "fil",
                table: "Files",
                newName: "RetentionUntilUtc");

            migrationBuilder.RenameColumn(
                name: "DeletedAt",
                schema: "fil",
                table: "Files",
                newName: "DeletedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "fil",
                table: "Files",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "geo",
                table: "Districts",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "geo",
                table: "Districts",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "idn",
                table: "DeviceTokens",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "LastSeenAt",
                schema: "idn",
                table: "DeviceTokens",
                newName: "LastSeenAtUtc");

            migrationBuilder.RenameColumn(
                name: "DisabledAt",
                schema: "idn",
                table: "DeviceTokens",
                newName: "DisabledAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "idn",
                table: "DeviceTokens",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "CompanyProfiles",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "CompanyProfiles",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "CompanyMembers",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "JoinedAt",
                schema: "prv",
                table: "CompanyMembers",
                newName: "JoinedAtUtc");

            migrationBuilder.RenameColumn(
                name: "DeactivatedAt",
                schema: "prv",
                table: "CompanyMembers",
                newName: "DeactivatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "CompanyMembers",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "EffectiveTo",
                schema: "cat",
                table: "CommissionRules",
                newName: "EffectiveToUtc");

            migrationBuilder.RenameColumn(
                name: "EffectiveFrom",
                schema: "cat",
                table: "CommissionRules",
                newName: "EffectiveFromUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "cat",
                table: "CommissionRules",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "UpdatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "AvailabilityRules",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "OccurredAt",
                schema: "ops",
                table: "AuditLogs",
                newName: "OccurredAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "ops",
                table: "AuditLogs",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameIndex(
                name: "IX_AuditLogs_EntityType_EntityId_OccurredAt",
                schema: "ops",
                table: "AuditLogs",
                newName: "IX_AuditLogs_EntityType_EntityId_OccurredAtUtc");

            migrationBuilder.RenameIndex(
                name: "IX_AuditLogs_ActorUserId_OccurredAt",
                schema: "ops",
                table: "AuditLogs",
                newName: "IX_AuditLogs_ActorUserId_OccurredAtUtc");

            migrationBuilder.RenameIndex(
                name: "IX_AuditLogs_Action_OccurredAt",
                schema: "ops",
                table: "AuditLogs",
                newName: "IX_AuditLogs_Action_OccurredAtUtc");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prv",
                table: "ApplicationChecks",
                newName: "CreatedAtUtc");

            migrationBuilder.RenameColumn(
                name: "CheckedAt",
                schema: "prv",
                table: "ApplicationChecks",
                newName: "CheckedAtUtc");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "WorkerProfiles",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Wards",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "UserSessions",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "Users",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "UserRoles",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "TermsAcceptances",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "StaffPermissions",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "StaffPasswordLinks",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "cat",
                table: "Services",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "cat",
                table: "ServiceCategories",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "RefreshTokens",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Provinces",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderServices",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderServiceAreas",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "Providers",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderBadges",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ProviderApplications",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "Permissions",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "OtpRequests",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "NotificationPreferences",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Municipalities",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "KycDocuments",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "ops",
                table: "IdempotencyRecords",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "fil",
                table: "Files",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "geo",
                table: "Districts",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "idn",
                table: "DeviceTokens",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "CompanyProfiles",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "CompanyMembers",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "cat",
                table: "CommissionRules",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "AvailabilityRules",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "ops",
                table: "AuditLogs",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                schema: "prv",
                table: "ApplicationChecks",
                type: "datetime2(3)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2(3)",
                oldDefaultValueSql: "DATEADD(MINUTE, 345, SYSUTCDATETIME())");

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)1,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)2,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)3,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)4,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)5,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)6,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)7,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)8,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)9,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)10,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)11,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)12,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)13,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)14,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)15,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)16,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)17,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)18,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)19,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)20,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)21,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)22,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)23,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)24,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "idn",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: (short)25,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 2,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 3,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 4,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 5,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.UpdateData(
                schema: "cat",
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: 6,
                column: "CreatedAtUtc",
                value: new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.CreateIndex(
                name: "UX_StaffPermissions_UserId_PermissionId_Active",
                schema: "idn",
                table: "StaffPermissions",
                columns: new[] { "UserId", "PermissionId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderServiceAreas_WardId",
                schema: "prv",
                table: "ProviderServiceAreas",
                column: "WardId")
                .Annotation("SqlServer:Include", new[] { "ProviderId" });

            migrationBuilder.CreateIndex(
                name: "UX_ProviderBadges_Current",
                schema: "prv",
                table: "ProviderBadges",
                columns: new[] { "ProviderId", "Badge", "CategoryId" },
                unique: true,
                filter: "[RevokedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_CommissionRules_CategoryId_Current",
                schema: "cat",
                table: "CommissionRules",
                column: "CategoryId",
                unique: true,
                filter: "[EffectiveToUtc] IS NULL");
        }
    }
}
