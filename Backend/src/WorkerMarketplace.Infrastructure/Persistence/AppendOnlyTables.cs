namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>
/// Tables whose rows must never be deleted and (apart from a few named columns) never changed.
/// A database trigger enforces it, so even a bug or a manual SQL statement can't rewrite history.
/// Corrections are new rows.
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
            ["Id", "ApplicationId", "CheckCode", "Passed", "CheckedByUserId", "CheckedAt", "Note", "CreatedAt",
             "CreatedByUserId"],
            []),
        new("ops", "AuditLogs",
            ["Id", "OccurredAt", "ActorUserId", "ActorRole", "Action", "EntityType", "EntityId", "BeforeJson",
             "AfterJson", "ReasonCodeId", "Note", "IpAddress", "CorrelationId", "CreatedAt", "CreatedByUserId"],
            []),
        new("bkg", "BookingStatusHistory",
            ["Id", "BookingId", "FromStatus", "ToStatus", "Action", "ActorUserId", "ActorRole", "ReasonCodeId", "Note",
             "OccurredAt", "CorrelationId", "CreatedAt", "CreatedByUserId"],
            []),
        new("bkg", "QuoteVersions",
            ["Id", "QuoteId", "VersionNo", "Subtotal", "Discount", "Total", "EstimatedDuration", "TermsText",
             "ProposedSlotStart", "ProposedSlotEnd", "ValidUntil", "SubmittedByUserId", "SubmittedAt", "CreatedAt",
             "CreatedByUserId"],
            ["Status", "DecidedByUserId", "DecidedAt", "DecisionChannel"]),
        new("bkg", "QuoteItems",
            ["Id", "QuoteVersionId", "LineNo", "ItemType", "Description", "Quantity", "Unit", "UnitPrice"],
            []),
        new("trs", "CaseMessages",
            ["Id", "PublicId", "CaseId", "AuthorUserId", "Visibility", "Body", "FileId", "CreatedAt", "CreatedByUserId"],
            []),

        // Reviews and replies are never edited (FR-REV-002); moderators can only hide and show them again.
        new("trs", "Reviews",
            ["Id", "PublicId", "BookingId", "ReviewerUserId", "ProviderId", "MemberUserId", "Rating", "Comment",
             "CreatedAt", "CreatedByUserId"],
            ["HiddenAt", "HiddenByUserId", "HiddenReasonCodeId"]),
        new("trs", "ReviewReplies",
            ["Id", "ReviewId", "AuthorUserId", "Body", "CreatedAt", "CreatedByUserId"],
            ["HiddenAt", "HiddenByUserId", "HiddenReasonCodeId"]),

        // Chat messages are never edited or deleted (FR-COMM-003); a report only adds who, when and why.
        new("com", "Messages",
            ["Id", "PublicId", "ConversationId", "SenderUserId", "Body", "FileId", "ClientMessageId", "CreatedAt",
             "CreatedByUserId"],
            ["ReportedAt", "ReportedByUserId", "ReportReasonCodeId", "ReportNote"]),

        // Money history is never rewritten (FR-PAY-007): exchanges with the payment company as they happened, and
        // ledger lines — a mistake is corrected by a reversal journal, not by an edit.
        new("pay", "PaymentTransactions",
            ["Id", "PaymentId", "Kind", "Gateway", "GatewayReference", "Status", "Amount", "PayloadJson", "ReceivedAt",
             "CreatedAt", "CreatedByUserId"],
            []),
        new("pay", "LedgerEntries",
            ["Id", "JournalId", "PublicId", "AccountId", "Debit", "Credit", "BookingId", "PaymentId", "RefundId",
             "PayoutId", "SettlementId", "ReversesEntryId", "Description", "PostedAt", "CreatedAt", "CreatedByUserId"],
            []),

        // A support agent's recommendation and first-party usage events are records, never edited.
        new("trs", "CaseRecommendations",
            ["Id", "CaseId", "AgentUserId", "RecommendedOutcomesJson", "Note", "CreatedAt", "CreatedByUserId"],
            []),
        new("ops", "ProductEvents",
            ["Id", "EventType", "UserId", "AnonymousId", "SessionPublicId", "OccurredAt", "PropsJson", "CreatedAt",
             "CreatedByUserId"],
            []),
    ];

    public static Definition Get(string schema, string table) =>
        All.Single(definition => definition.Schema == schema && definition.Table == table);

    /// <summary>SQL that creates the trigger (used by migrations).</summary>
    public static string CreateTriggerSql(Definition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var tableName = definition.Schema + "." + definition.Table;
        var qualifiedTable = "[" + definition.Schema + "].[" + definition.Table + "]";
        var qualifiedTrigger = "[" + definition.Schema + "].[" + definition.TriggerName + "]";
        var protectedColumnsChanged = string.Join(
            " OR ",
            definition.ProtectedColumns.Select(column => "UPDATE([" + column + "])"));
        var message = definition.ChangeableColumns.Length == 0
            ? tableName + " is append-only: rows cannot be changed."
            : tableName + " is append-only: only " + string.Join(", ", definition.ChangeableColumns) + " can change.";

        string[] lines =
        [
            "CREATE TRIGGER " + qualifiedTrigger + " ON " + qualifiedTable + " AFTER UPDATE, DELETE AS",
            "BEGIN",
            "    SET NOCOUNT ON;",
            "    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;",
            "    IF NOT EXISTS (SELECT 1 FROM inserted)",
            "        THROW 51000, '" + tableName + " is append-only: rows cannot be deleted.', 1;",
            "    IF " + protectedColumnsChanged,
            "        THROW 51001, '" + message + "', 1;",
            "END",
        ];
        return string.Join("\n", lines) + "\n";
    }

    public static string DropTriggerSql(Definition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return $"DROP TRIGGER IF EXISTS [{definition.Schema}].[{definition.TriggerName}];";
    }
}
