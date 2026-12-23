using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Realtime;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Realtime;

/// <summary>
/// <c>/hubs/realtime</c> (API §13): live updates for open screens. Signed-in people only (the access token travels in
/// the <c>access_token</c> query value, as browsers can't set headers on WebSockets). Each connection joins its
/// person's <c>user:{id}</c> group; a booking's screen joins <c>booking:{id}</c> (kept in <see cref="ConnectionRegistry"/>), allowed only for the booking's
/// parties — anyone else gets <c>NOT_FOUND</c>, the same as for a booking that doesn't exist.
/// </summary>
[Authorize]
internal sealed class RealtimeHub(BookingParties parties, ConnectionRegistry registry) : Hub
{
    public override async Task OnConnectedAsync()
    {
        registry.Connect(PublicId(), Context.ConnectionId);
        await base.OnConnectedAsync().ConfigureAwait(false);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        registry.Disconnect(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
    }

    /// <summary>Follow one booking's changes (its detail screen is open).</summary>
    public async Task JoinBooking(Guid bookingId)
    {
        if (!await parties.IsPartyAsync(InternalId(), bookingId, Context.ConnectionAborted).ConfigureAwait(false))
        {
            throw new HubException(ErrorCodes.NotFound);
        }

        registry.Watch(bookingId, Context.ConnectionId);
    }

    /// <summary>Stop following a booking (its screen was closed).</summary>
    public void LeaveBooking(Guid bookingId) => registry.StopWatching(bookingId, Context.ConnectionId);

    private Guid PublicId() =>
        Guid.TryParse(Context.User?.FindFirst(AuthClaims.Subject)?.Value, out var id)
            ? id
            : throw new HubException(ErrorCodes.Unauthenticated);

    private long InternalId() =>
        long.TryParse(Context.User?.FindFirst(AuthClaims.InternalUserId)?.Value, NumberStyles.None,
            CultureInfo.InvariantCulture, out var id)
            ? id
            : throw new HubException(ErrorCodes.Unauthenticated);
}
