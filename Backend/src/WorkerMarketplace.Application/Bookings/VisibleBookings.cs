using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Read access to a booking for both sides: the customer, the worker or company admin of its provider, and the member
/// the job is (or was) assigned to. Anyone else gets "not found".
/// </summary>
public sealed class VisibleBookings(
    IAppDbContext db,
    ICurrentUser currentUser,
    CurrentProviderLookup providers,
    BookingLookups lookups)
{
    /// <summary>The booking when the caller is on either side of it; otherwise "not found".</summary>
    public async Task<Booking> FindAsync(Guid bookingId, CancellationToken ct)
    {
        var booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.PublicId == bookingId, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        var userId = currentUser.RequireUserId();
        if (currentUser.Role == nameof(RoleId.Customer))
        {
            return booking.CustomerUserId == userId ? booking : throw AppException.NotFound();
        }

        if (currentUser.Role is nameof(RoleId.IndividualWorker) or nameof(RoleId.CompanyAdmin))
        {
            var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
            if (booking.ProviderId == provider.Id)
            {
                return booking;
            }
        }

        if (currentUser.Role == nameof(RoleId.CompanyMember))
        {
            var (company, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
            var mine = lookups.AssignedToMember(
                db.Set<Booking>().Where(b => b.Id == booking.Id && b.ProviderId == company.Id),
                membership!.UserId, includePast: true);
            if (await mine.AnyAsync(ct).ConfigureAwait(false))
            {
                return booking;
            }
        }

        throw AppException.NotFound();
    }
}
