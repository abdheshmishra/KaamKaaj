namespace WorkerMarketplace.Application.Realtime;

/// <summary>
/// Sends live updates to open website and app screens (SignalR hub, API §13, D-097). Events carry ids and status only;
/// the screen then reads the details through the normal API, with its normal access checks.
/// </summary>
public interface IRealtimePublisher
{
    /// <summary>
    /// To everyone watching the booking (its <c>booking:{id}</c> group, when given) and every open connection of these
    /// people (their <c>user:{id}</c> groups) — each connection once.
    /// </summary>
    Task SendAsync(Guid? bookingPublicId, IReadOnlyCollection<Guid> userPublicIds, string eventName, object payload,
        CancellationToken ct);

    /// <summary>Takes this person's connections off the booking (the job was moved to someone else).</summary>
    Task RemoveFromBookingAsync(Guid userPublicId, Guid bookingPublicId, CancellationToken ct);
}
