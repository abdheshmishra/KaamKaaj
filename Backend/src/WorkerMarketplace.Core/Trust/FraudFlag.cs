using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Trust;

/// <summary>
/// Something a person should look at: raised by a rule or by staff. A flag never penalises anyone by itself
/// (FR-TRS-004).
/// </summary>
public sealed class FraudFlag : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long? SubjectUserId { get; set; }
    public long? ProviderId { get; set; }
    public long? BookingId { get; set; }

    /// <summary>For example many-cancellations, cash-mismatch, otp-failures.</summary>
    public string FlagType { get; set; } = "";

    public FraudFlagSource Source { get; set; }
    public FraudFlagSeverity Severity { get; set; }
    public FraudFlagStatus Status { get; set; } = FraudFlagStatus.Open;
    public string? Note { get; set; }
    public long? ResolvedByUserId { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum FraudFlagSource
{
    Rule,
    Admin,
}

public enum FraudFlagSeverity
{
    Low,
    Medium,
    High,
}

public enum FraudFlagStatus
{
    Open,
    Dismissed,
    Actioned,
}
