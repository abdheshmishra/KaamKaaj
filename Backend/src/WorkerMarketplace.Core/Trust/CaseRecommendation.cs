using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Trust;

/// <summary>A support agent's suggested outcome for a case; the admin decides. Never changed afterwards.</summary>
public sealed class CaseRecommendation : CreationAuditedEntity
{
    public long Id { get; set; }
    public long CaseId { get; set; }
    public long AgentUserId { get; set; }
    public string RecommendedOutcomesJson { get; set; } = "[]";
    public string Note { get; set; } = "";
}
