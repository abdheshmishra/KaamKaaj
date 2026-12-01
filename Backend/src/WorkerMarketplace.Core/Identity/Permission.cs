using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.Permissions — staff permissions (seeded), e.g. <c>kyc.review</c>.</summary>
public sealed class Permission : AuditedEntity
{
    public short Id { get; set; }
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
}
