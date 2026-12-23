using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Push addresses of signed-in phones (FR-NOT-002). One row per address: registering again refreshes it, and an
/// address that was another person's moves to the caller (the phone changed hands). Signing out turns it off
/// (<see cref="SessionService.LogoutAsync"/>).
/// </summary>
public sealed class DeviceTokenService(IAppDbContext db, IClock clock, IPushSender push)
{
    /// <summary>PUT /me/device-tokens.</summary>
    public async Task<DeviceTokenRegistered> RegisterAsync(long userId, Guid sessionPublicId, DeviceTokenRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.UtcNow.UtcDateTime;
        var session = await db.Set<UserSession>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.PublicId == sessionPublicId && s.UserId == userId && s.RevokedAt == null, ct)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();

        var token = request.Token!.Trim();
        var row = await db.Set<DeviceToken>().FirstOrDefaultAsync(d => d.Token == token, ct).ConfigureAwait(false);
        if (row is null)
        {
            row = new DeviceToken { Token = token };
            db.Set<DeviceToken>().Add(row);
        }

        row.UserId = userId;
        row.SessionId = session.Id;
        // The app comes from the session, so a phone can't register for the other app's messages.
        row.App = session.App;
        row.Platform = request.Platform!;
        row.LastSeenAt = now;
        row.DisabledAt = null;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new DeviceTokenRegistered(true, now);
    }

    /// <summary>POST /me/device-tokens/disable. Someone else's (or an unknown) address is "not found".</summary>
    public async Task DisableAsync(long userId, DisableDeviceTokenRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var token = request.Token!.Trim();
        var row = await db.Set<DeviceToken>()
            .FirstOrDefaultAsync(d => d.Token == token && d.UserId == userId, ct)
            .ConfigureAwait(false) ?? throw AppException.NotFound();
        if (row.DisabledAt is null)
        {
            row.DisabledAt = clock.UtcNow.UtcDateTime;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sends one message to every phone of this person that still has push on; addresses the push service no longer
    /// knows are turned off. Used by the development test command and by notifications (D-096).
    /// </summary>
    /// <param name="userId">The person.</param>
    /// <param name="title">Notification title.</param>
    /// <param name="body">Notification text.</param>
    /// <param name="data">Sent with the message (for example the link to open).</param>
    /// <param name="app">Only phones of this app (a customer notification goes to the customer app); null for all.</param>
    /// <param name="ct">Cancellation.</param>
    public async Task<PushResult> SendToUserAsync(long userId, string title, string body,
        IReadOnlyDictionary<string, string> data, ClientApp? app, CancellationToken ct)
    {
        var tokens = await db.Set<DeviceToken>().AsNoTracking()
            .Where(d => d.UserId == userId && d.DisabledAt == null && (app == null || d.App == app))
            .Select(d => d.Token)
            .ToListAsync(ct).ConfigureAwait(false);
        if (tokens.Count == 0)
        {
            return new PushResult(0, [], []);
        }

        var result = await push.SendAsync(tokens, title, body, data, ct).ConfigureAwait(false);
        if (result.Gone.Count > 0)
        {
            var now = clock.UtcNow.UtcDateTime;
            await db.Set<DeviceToken>()
                .Where(d => result.Gone.Contains(d.Token))
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.DisabledAt, now), ct)
                .ConfigureAwait(false);
        }

        return result;
    }
}
