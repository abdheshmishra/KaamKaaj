using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>The customer's bookings: the list, one booking, and its status history.</summary>
public sealed class CustomerBookingQueries(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    BookingLookups lookups,
    ReviewService reviews)
{
    public const string ReviewAvailable = "review-available";

    public const string Upcoming = "upcoming";
    public const string Past = "past";
    public const string Cancelled = "cancelled";

    /// <summary>
    /// GET /bookings?group=upcoming|past|cancelled. Upcoming shows the soonest first; the other groups the latest
    /// first.
    /// </summary>
    public async Task<BookingPage<CustomerBookingItem>> ListAsync(string? group, string? cursor, int? limit,
        string language, CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        var mine = db.Set<Booking>().Where(b => b.CustomerUserId == customerId);
        var (query, order) = (group ?? Upcoming) switch
        {
            Upcoming => (mine.Where(b => EF.Constant(BookingStatuses.Active).Contains(b.Status)), BookingOrder.SoonestFirst),
            Past => (mine.Where(b => EF.Constant(BookingStatuses.Finished).Contains(b.Status)), BookingOrder.LatestFirst),
            Cancelled => (mine.Where(b => b.Status == BookingStatus.Cancelled), BookingOrder.LatestFirst),
            _ => throw FieldErrors.Invalid("group", "INVALID_VALUE"),
        };

        var (page, nextCursor) = await BookingLookups.PageAsync(query, order, cursor, limit, ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(page.Select(b => b.ServiceId), language, ct).ConfigureAwait(false);
        var providers = await lookups.ProvidersAsync(page.Select(b => b.ProviderId), ct).ConfigureAwait(false);
        var reviewed = await reviews.ReviewedAsync(customerId, page.Select(b => b.Id), ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var items = page.Select(b => new CustomerBookingItem(b.PublicId, b.BookingNumber, b.BookingType, b.Status,
                services[b.ServiceId], providers[b.ProviderId], b.SlotStart, b.FinalAmount ?? b.EstimatedTotal,
                ActionNeeded: ReviewService.CanReview(b, now) && !reviewed.Contains(b.Id) ? ReviewAvailable : null))
            .ToList();
        return new BookingPage<CustomerBookingItem>(items, nextCursor);
    }

    /// <summary>GET /bookings/{id}: one of the caller's own bookings.</summary>
    public async Task<CustomerBookingDetail> GetAsync(Guid bookingId, string language, CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        var booking = await db.Set<Booking>().AsNoTracking()
                          .FirstOrDefaultAsync(b => b.PublicId == bookingId && b.CustomerUserId == customerId, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();

        var services = await lookups.ServicesAsync([booking.ServiceId], language, ct).ConfigureAwait(false);
        var providers = await lookups.ProvidersAsync([booking.ProviderId], ct).ConfigureAwait(false);
        var addressLabel = await db.Set<Address>().Where(a => a.Id == booking.AddressId).Select(a => a.Label)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var photos = await lookups.PhotosAsync(booking.Id, ct).ConfigureAwait(false);
        var members = await lookups.MembersAsync([booking.Id], ct).ConfigureAwait(false);
        (long UserId, MemberRef Ref)? member = members.TryGetValue(booking.Id, out var found) ? found : null;
        var contact = await ContactAsync(booking, member?.UserId, ct).ConfigureAwait(false);
        var cancellation = await lookups.CancellationAsync(booking, language, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var reviewed = (await reviews.ReviewedAsync(customerId, [booking.Id], ct).ConfigureAwait(false)).Count > 0;
        var actions = AllowedActions.For(booking, BookingCaller.Customer, now).ToList();
        if (!reviewed && ReviewService.CanReview(booking, now))
        {
            actions.Add(BookingActions.Review);
        }

        // The provider's notes from handing in the work: the latest hand-in in the history.
        var workNotes = booking.WorkSubmittedAt is null
            ? null
            : await db.Set<BookingStatusChange>().AsNoTracking()
                .Where(c => c.BookingId == booking.Id && c.ToStatus == BookingStatus.WorkSubmitted)
                .OrderByDescending(c => c.Id)
                .Select(c => c.Note)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return new CustomerBookingDetail(
            booking.PublicId,
            booking.BookingNumber,
            booking.BookingType,
            booking.Status,
            actions,
            services[booking.ServiceId],
            booking.Quantity,
            booking.SlotStart,
            booking.SlotEnd,
            new CustomerAddress(addressLabel, booking.AddressText, booking.WardId, booking.Latitude, booking.Longitude),
            booking.Description,
            photos,
            providers[booking.ProviderId],
            member?.Ref,
            contact,
            booking.PaymentMethod,
            new CustomerPrice(booking.EstimatedTotal, booking.FinalAmount ?? booking.EstimatedTotal, booking.VisitFee),
            booking.Status == BookingStatus.Requested ? booking.ResponseDueAt : null,
            booking.AssignDueAt,
            cancellation,
            booking.CompletedAt,
            booking.CompletedAt is { } completed ? ReviewService.DueAt(completed) : null,
            reviewed)
        {
            WorkSubmittedAtUtc = booking.WorkSubmittedAt,
            WorkNotes = workNotes,
            Etag = Concurrency.ETag(booking.RowVersion),
        };
    }

    /// <summary>
    /// Phones only while the job is under way. A company shows its office phone and, once one is assigned, the
    /// member's phone.
    /// </summary>
    private async Task<ContactPhones> ContactAsync(Booking booking, long? memberUserId, CancellationToken ct)
    {
        if (!BookingStatuses.ShowsPhones(booking.Status))
        {
            return new ContactPhones(null, null, null);
        }

        var provider = await db.Set<Provider>().AsNoTracking().FirstAsync(p => p.Id == booking.ProviderId, ct)
            .ConfigureAwait(false);
        if (provider.Type == ProviderType.Individual)
        {
            return new ContactPhones(await lookups.PhoneOfAsync(provider.OwnerUserId, ct).ConfigureAwait(false),
                null, null);
        }

        var companyPhone = await db.Set<CompanyProfile>().Where(c => c.ProviderId == provider.Id)
            .Select(c => c.ContactPhone).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var memberPhone = memberUserId is { } memberId
            ? await lookups.PhoneOfAsync(memberId, ct).ConfigureAwait(false)
            : null;
        return new ContactPhones(null, memberPhone, companyPhone);
    }
}
