using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Operations;

/// <summary>
/// ops.IdempotencyRecords — the first answer to a request sent with an <c>Idempotency-Key</c>, kept 24 hours
/// so a retry gets the same answer instead of doing the action twice.
/// </summary>
public sealed class IdempotencyRecord : AuditedEntity
{
    public long UserId { get; set; }
    public string IdempotencyKey { get; set; } = "";

    /// <summary>Method + route, e.g. <c>POST /api/v1/uploads</c>.</summary>
    public string Endpoint { get; set; } = "";

    /// <summary>
    /// SHA-256 of method, path and body. The same key with a different request is refused
    /// (422 IDEMPOTENCY_KEY_REUSED).
    /// </summary>
    public byte[] RequestHash { get; set; } = [];
    public short ResponseStatus { get; set; }
    public string? ResponseBodyJson { get; set; }
    public DateTime ExpiresAt { get; set; }
}
