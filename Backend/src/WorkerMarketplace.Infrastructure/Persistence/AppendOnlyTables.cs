namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>
/// Tables whose rows must never be deleted and (apart from a few named columns) never changed
/// (DATABASE_SCHEMA §1 "Append-only"). A database trigger enforces it, so even a bug or a manual SQL
/// statement can't rewrite history. Corrections are new rows.
/// </summary>
public static class AppendOnlyTables
{
    public sealed record Definition(string Schema, string Table, string[] ProtectedColumns, string[] ChangeableColumns)
    {
        public string TriggerName => $"TR_{Table}_AppendOnly";
    }

    public static readonly IReadOnlyList<Definition> All =
    [
        new("idn", "StaffPermissions",
            ["Id", "UserId", "PermissionId", "GrantedByUserId", "GrantedAt", "CreatedAt", "CreatedByUserId"],
            ["RevokedByUserId", "RevokedAt"]),
        new("idn", "OtpRequests",
            ["Id", "PhoneNumber", "UserId", "Purpose", "CodeHash", "ExpiresAt", "MaxAttempts", "RequestIp",
             "DeviceId", "CreatedAt", "CreatedByUserId"],
            ["AttemptCount", "ConsumedAt", "InvalidatedAt"]),
        new("idn", "RefreshTokens",
            ["Id", "SessionId", "UserId", "TokenHash", "FamilyId", "ExpiresAt", "CreatedAt", "CreatedByUserId"],
            ["UsedAt", "ReplacedByTokenId", "RevokedAt"]),
        new("idn", "TermsAcceptances",
            ["Id", "UserId", "DocumentType", "DocumentVersion", "ConfirmedOver18", "AcceptedAt", "IpAddress",
             "CreatedAt", "CreatedByUserId"],
            []),
        new("cat", "CommissionRules",
            ["Id", "CategoryId", "CommissionPercent", "EffectiveFrom", "CreatedAt", "CreatedByUserId"],
            ["EffectiveTo"]),
        new("prv", "ApplicationChecks",
            ["Id", "ApplicationId", "CheckCode", "Passed", "CheckedByUserId", "CheckedAt", "Note", "CreatedAt", "CreatedByUserId"],
            []),
        new("ops", "AuditLogs",
            ["Id", "OccurredAt", "ActorUserId", "ActorRole", "Action", "EntityType", "EntityId", "BeforeJson",
             "AfterJson", "ReasonCodeId", "Note", "IpAddress", "CorrelationId", "CreatedAt", "CreatedByUserId"],
            []),
    ];

    public static Definition Get(string schema, string table) =>
        All.Single(d => d.Schema == schema && d.Table == table);

    /// <summary>SQL that creates the trigger (used by migrations).</summary>
    public static string CreateTriggerSql(Definition d)
    {
        ArgumentNullException.ThrowIfNull(d);
        var protectedCheck = string.Join(" OR ", d.ProtectedColumns.Select(c => "UPDATE([" + c + "])"));
        var message = d.ChangeableColumns.Length == 0
            ? d.Schema + "." + d.Table + " is append-only: rows cannot be changed."
            : d.Schema + "." + d.Table + " is append-only: only " + string.Join(", ", d.ChangeableColumns) + " can change.";

        string[] lines =
        [
            "CREATE TRIGGER [" + d.Schema + "].[" + d.TriggerName + "] ON [" + d.Schema + "].[" + d.Table + "] AFTER UPDATE, DELETE AS",
            "BEGIN",
            "    SET NOCOUNT ON;",
            "    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;",
            "    IF NOT EXISTS (SELECT 1 FROM inserted)",
            "        THROW 51000, '" + d.Schema + "." + d.Table + " is append-only: rows cannot be deleted.', 1;",
            "    IF " + protectedCheck,
            "        THROW 51001, '" + message + "', 1;",
            "END",
        ];
        return string.Join("\n", lines) + "\n";
    }

    public static string DropTriggerSql(Definition d)
    {
        ArgumentNullException.ThrowIfNull(d);
        return $"DROP TRIGGER IF EXISTS [{d.Schema}].[{d.TriggerName}];";
    }
}
