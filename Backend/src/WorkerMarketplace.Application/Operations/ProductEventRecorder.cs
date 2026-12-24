using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Operations;

/// <summary>
/// First-party product events (FR-ADM-013, UX-40, step 10.5, D-119): recorded by the server where the thing happens,
/// with ids and counts only — never names, phones, addresses or search text. No third-party trackers. Staff actions are
/// not counted. Logged-out visitors are linked only by the app-made <c>X-Anonymous-Id</c>.
/// </summary>
public sealed partial class ProductEventRecorder(
    IAppDbContext db,
    ICurrentUser currentUser,
    IRequestContext request,
    IClock clock,
    ILogger<ProductEventRecorder> logger)
{
    /// <summary>Adds the event to the pending changes; it is saved with the caller's own save.</summary>
    public void Add(string eventType, object? props = null)
    {
        if (New(eventType, props) is { } productEvent)
        {
            db.Set<ProductEvent>().Add(productEvent);
        }
    }

    /// <summary>Saves the event now (for reads). A failure is logged, never shown to the person.</summary>
    public async Task RecordAsync(string eventType, object? props, CancellationToken ct)
    {
        if (New(eventType, props) is not { } productEvent)
        {
            return;
        }

        var entry = db.Set<ProductEvent>().Add(productEvent);
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException error)
        {
            entry.State = EntityState.Detached;
            LogFailed(logger, eventType, error);
        }
    }

    private ProductEvent? New(string eventType, object? props)
    {
        if (!ProductEventTypes.All.Contains(eventType) || currentUser.Role is "Admin" or "Support")
        {
            return null;
        }

        var userId = currentUser.UserId;
        return new ProductEvent
        {
            EventType = eventType,
            UserId = userId,
            AnonymousId = userId is null ? request.AnonymousId : null,
            OccurredAt = clock.UtcNow.UtcDateTime,
            PropsJson = props is null ? null : JsonSerializer.Serialize(props, JsonOptions),
        };
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Product event {EventType} was not saved")]
    private static partial void LogFailed(ILogger logger, string eventType, Exception error);
}
