using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.TermsAcceptances — permanent record of what a user agreed to, and when.</summary>
public sealed class TermsAcceptance : CreationAuditedEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public TermsDocumentType DocumentType { get; set; }
    public string DocumentVersion { get; set; } = "";
    public bool ConfirmedOver18 { get; set; }
    public DateTime AcceptedAt { get; set; }
    public string? IpAddress { get; set; }
}
