using Microsoft.AspNetCore.SignalR;
using WorkerMarketplace.Application.Realtime;

namespace WorkerMarketplace.API.Realtime;

/// <summary>Sends live updates through the hub, each connection once (D-097).</summary>
internal sealed class SignalRRealtimePublisher(IHubContext<RealtimeHub> hub, ConnectionRegistry registry)
    : IRealtimePublisher
{
    public Task SendAsync(Guid? bookingPublicId, IReadOnlyCollection<Guid> userPublicIds, string eventName,
        object payload, CancellationToken ct)
    {
        var connections = registry.Recipients(userPublicIds, bookingPublicId);
        return connections.Count == 0
            ? Task.CompletedTask
            : hub.Clients.Clients(connections).SendAsync(eventName, payload, ct);
    }

    public Task RemoveFromBookingAsync(Guid userPublicId, Guid bookingPublicId, CancellationToken ct)
    {
        registry.StopWatching(bookingPublicId, userPublicId);
        return Task.CompletedTask;
    }
}
