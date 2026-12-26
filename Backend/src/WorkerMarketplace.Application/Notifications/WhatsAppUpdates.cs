using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Notifications;

/// <summary>
/// WhatsApp messages for a booking made, accepted and finished (D-131): to the customer, the provider side and every
/// active admin. Unlike the app's notifications, the person who did it is told too, as a confirmation. Each person
/// gets an outbox row of their own, so one number that fails never holds up the others.
/// </summary>
public sealed class WhatsAppUpdates(IAppDbContext db, IClock clock, NotificationPlanner planner)
{
    /// <summary>Outbox type of a WhatsApp row.</summary>
    public const string MessageType = "whatsapp.booking-update";

    private static readonly TimeSpan NepalOffset = TimeSpan.FromMinutes(345);

    /// <summary>Adds the rows for this event; the caller saves. Safe to repeat: a person already queued is skipped.</summary>
    public async Task QueueAsync(OutboxMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!WhatsAppTemplates.Covers(message.MessageType))
        {
            return;
        }

        using var payload = JsonDocument.Parse(message.PayloadJson);
        if (!payload.RootElement.TryGetProperty("bookingId", out var idText) || !idText.TryGetGuid(out var bookingId))
        {
            return;
        }

        var booking = await db.Set<Booking>().AsNoTracking().Where(b => b.PublicId == bookingId)
            .Select(b => new { b.Id, b.CustomerUserId, b.ProviderId }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (booking is null)
        {
            return;
        }

        var people = new List<(long UserId, WhatsAppAudience Audience)> { (booking.CustomerUserId, WhatsAppAudience.Customer) };
        people.AddRange((await planner.ProviderSideAsync(booking.ProviderId, booking.Id, adminsOnly: false, ct)
            .ConfigureAwait(false)).Select(p => (p.UserId, WhatsAppAudience.Provider)));
        people.AddRange((await ActiveAdminsAsync(ct).ConfigureAwait(false)).Select(id => (id, WhatsAppAudience.Admin)));

        var prefix = $"wa:{message.Id}:";
        var queued = await db.Set<OutboxMessage>().AsNoTracking().Where(m => m.IdempotencyKey.StartsWith(prefix))
            .Select(m => m.IdempotencyKey).ToListAsync(ct).ConfigureAwait(false);
        foreach (var (userId, audience) in people.DistinctBy(p => p.UserId))
        {
            var key = prefix + userId.ToString(CultureInfo.InvariantCulture);
            if (queued.Contains(key))
            {
                continue;
            }

            db.Set<OutboxMessage>().Add(new OutboxMessage
            {
                MessageType = MessageType,
                Channel = OutboxChannel.WhatsApp,
                PayloadJson = JsonSerializer.Serialize(new Row(message.MessageType, bookingId, userId, audience.ToString())),
                IdempotencyKey = key,
                NextAttemptAt = clock.UtcNow.UtcDateTime,
            });
        }
    }

    /// <summary>
    /// The message for one row and the number it goes to, read at sending time; null when there is nobody to send to
    /// (no phone, account removed, or an admin who no longer works here).
    /// </summary>
    public async Task<(string Phone, WhatsAppMessage Message)?> BuildAsync(OutboxMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        var row = JsonSerializer.Deserialize<Row>(message.PayloadJson)!;
        var audience = Enum.Parse<WhatsAppAudience>(row.Audience);
        var phone = await db.Set<User>().AsNoTracking()
            .Where(u => u.Id == row.UserId && u.AnonymisedAt == null
                        && (audience != WhatsAppAudience.Admin || u.Status == UserStatus.Active))
            .Select(u => u.PhoneNumber).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var booking = await db.Set<Booking>().AsNoTracking().Where(b => b.PublicId == row.BookingId)
            .Select(b => new { b.BookingNumber, b.CustomerUserId, b.ProviderId, b.ServiceId, b.SlotStart })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (phone is null || booking is null)
        {
            return null;
        }

        var service = await db.Set<Service>().AsNoTracking().Where(s => s.Id == booking.ServiceId)
            .Select(s => s.NameEn).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var customer = await db.Set<User>().AsNoTracking().Where(u => u.Id == booking.CustomerUserId)
            .Select(u => u.FullName).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == booking.ProviderId)
            .Select(p => new { p.Type, p.DisplayName }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var providerName = provider?.Type == ProviderType.Individual
            ? NotificationPlanner.FirstName(provider.DisplayName)
            : provider?.DisplayName;

        string[] values =
        [
            Clean(booking.BookingNumber, "-"),
            Clean(service, "a service"),
            Clean(NotificationPlanner.FirstName(customer), "the customer"),
            Clean(providerName, "the provider"),
            NepalTimeText(booking.SlotStart),
        ];
        var template = WhatsAppTemplates.For(row.Event, audience);
        return (phone, new WhatsAppMessage(template.Name, values, template.Fill(values)));
    }

    /// <summary>"Fri 1 Jan 2027, 10:00 AM", Nepal time.</summary>
    internal static string NepalTimeText(DateTime utc) =>
        (utc + NepalOffset).ToString("ddd d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture);

    /// <summary>Meta refuses empty values, line breaks and runs of spaces.</summary>
    internal static string Clean(string? value, string whenEmpty)
    {
        var words = (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? whenEmpty : string.Join(' ', words);
    }

    private Task<List<long>> ActiveAdminsAsync(CancellationToken ct) =>
        db.Set<User>().AsNoTracking()
            .Where(u => u.IsStaff && u.Status == UserStatus.Active && u.PhoneNumber != null
                        && db.Set<UserRole>().Any(r => r.UserId == u.Id && r.RoleId == RoleId.Admin && r.RevokedAt == null))
            .Select(u => u.Id).ToListAsync(ct);

    private sealed record Row(string Event, Guid BookingId, long UserId, string Audience);
}
