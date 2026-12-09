using System.Text.Json;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Communication;

namespace WorkerMarketplace.Application.Communication;

/// <summary>
/// Adds "tell people about this" rows to com.OutboxMessages. The caller saves them together with the change they
/// describe. Nothing sends them yet: push, SMS and live updates come with the notifications module.
/// </summary>
public sealed class OutboxWriter(IAppDbContext db, IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <param name="messageType">What happened, e.g. <c>booking.accepted</c>.</param>
    /// <param name="payload">What the sender needs, saved as JSON (ids, never phone numbers).</param>
    /// <param name="idempotencyKey">Unique per event, e.g. <c>booking.accepted:&lt;bookingId&gt;</c>.</param>
    public void Add(string messageType, object payload, string idempotencyKey) =>
        db.Set<OutboxMessage>().Add(new OutboxMessage
        {
            MessageType = messageType,
            PayloadJson = JsonSerializer.Serialize(payload, Json),
            IdempotencyKey = idempotencyKey,
            NextAttemptAt = clock.UtcNow.UtcDateTime,
        });
}
