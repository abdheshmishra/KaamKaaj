using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Realtime;

/// <summary>
/// The people on a booking (API §0.3 "Booking party"): its customer, the individual worker, the active admins of its
/// company and the member on its active assignment (or, after it ended, the member who had it then). Staff are never booking parties.
/// </summary>
public sealed class BookingParties(IAppDbContext db)
{
    /// <summary>Whether this person may follow the booking live.</summary>
    public async Task<bool> IsPartyAsync(long userId, Guid bookingPublicId, CancellationToken ct)
    {
        var booking = await db.Set<Booking>().AsNoTracking().Where(b => b.PublicId == bookingPublicId)
            .Select(b => new { b.Id }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (booking is null)
        {
            return false;
        }

        var isStaff = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => u.IsStaff)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return !isStaff && (await PeopleAsync(booking.Id, ct).ConfigureAwait(false)).Contains(userId);
    }

    /// <summary>Every party's internal user id.</summary>
    public async Task<HashSet<long>> PeopleAsync(long bookingId, CancellationToken ct)
    {
        var booking = await db.Set<Booking>().AsNoTracking().Where(b => b.Id == bookingId)
            .Select(b => new { b.CustomerUserId, b.ProviderId }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (booking is null)
        {
            return [];
        }

        var people = new HashSet<long> { booking.CustomerUserId };
        people.UnionWith(await ProviderAdminsAsync(booking.ProviderId, ct).ConfigureAwait(false));
        // The member on the active assignment — or, once the booking ended (cancelled / completed), the member who had
        // it then. A member the job was moved away from is no longer a party.
        var member = await db.Set<BookingAssignment>().AsNoTracking()
            .Where(a => a.BookingId == bookingId && a.MemberUserId != null
                        && (a.IsActive || a.EndReason != AssignmentEndReason.Reassigned))
            .OrderByDescending(a => a.IsActive).ThenByDescending(a => a.Id)
            .Select(a => a.MemberUserId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (member is { } m)
        {
            people.Add(m);
        }

        return people;
    }

    /// <summary>The individual worker, or a company's active admins.</summary>
    public async Task<List<long>> ProviderAdminsAsync(long providerId, CancellationToken ct)
    {
        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == providerId)
            .Select(p => new { p.Type, p.OwnerUserId }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (provider is null)
        {
            return [];
        }

        if (provider.Type == ProviderType.Individual)
        {
            return [provider.OwnerUserId];
        }

        return await db.Set<CompanyMember>().AsNoTracking()
            .Where(m => m.CompanyProviderId == providerId && m.Status == MemberStatus.Active
                        && m.MemberRole == MemberRole.CompanyAdmin)
            .Select(m => m.UserId).ToListAsync(ct).ConfigureAwait(false);
    }
}
