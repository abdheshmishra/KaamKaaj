using System.Text.Json;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Operations;

/// <summary>
/// Writes ops.AuditLogs entries. <see cref="Add"/> joins the caller's save (so the entry and the change succeed or fail
/// together); <see cref="RecordNowAsync"/> saves at once (for failed attempts that are about to return an error).
/// Never pass passwords, codes, tokens or document contents in <c>after</c>.
/// </summary>
public sealed class AuditTrail(IAppDbContext db, IClock clock, IRequestContext request)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Add(string action, string entityType, string entityId, long? actorUserId, string actorRole,
        object? after = null, string? note = null, object? before = null, int? reasonCodeId = null)
    {
        db.Set<AuditLog>().Add(new AuditLog
        {
            OccurredAt = clock.UtcNow.UtcDateTime,
            ActorUserId = actorUserId,
            ActorRole = actorRole,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            BeforeJson = before is null ? null : JsonSerializer.Serialize(before, Json),
            AfterJson = after is null ? null : JsonSerializer.Serialize(after, Json),
            ReasonCodeId = reasonCodeId,
            Note = note is { Length: > 1000 } ? note[..1000] : note,
            IpAddress = request.IpAddress is { Length: <= 45 } ip ? ip : null,
            CorrelationId = request.CorrelationId is { Length: <= 64 } id ? id : null,
        });
    }

    public async Task RecordNowAsync(string action, string entityType, string entityId, long? actorUserId,
        string actorRole, object? after = null, CancellationToken cancellationToken = default)
    {
        Add(action, entityType, entityId, actorUserId, actorRole, after);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
