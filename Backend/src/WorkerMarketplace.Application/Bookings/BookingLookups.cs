using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>How a booking list is ordered. Every order ends with the booking Id, so paging never skips a row.</summary>
internal enum BookingOrder
{
    SoonestFirst,
    LatestFirst,
    AnswerDueFirst,
}

/// <summary>
/// The reads shared by every booking list and detail: paging, and the names that go with a page of bookings
/// (services, providers, areas, people). Each is loaded once per page, not once per booking.
/// </summary>
public sealed class BookingLookups(IAppDbContext db, FileService files)
{
    internal static async Task<(List<Booking> Page, string? NextCursor)> PageAsync(IQueryable<Booking> query,
        BookingOrder order, string? cursorText, int? limit, CancellationToken ct)
    {
        var cursor = ListCursor.Decode(cursorText);
        var take = ListCursor.Limit(limit);
        if (cursor is { SortValue: { } after })
        {
            var lastId = cursor.LastId;
            query = order switch
            {
                BookingOrder.SoonestFirst => query.Where(b => b.SlotStart > after
                                                              || (b.SlotStart == after && b.Id > lastId)),
                BookingOrder.LatestFirst => query.Where(b => b.SlotStart < after
                                                             || (b.SlotStart == after && b.Id < lastId)),
                _ => query.Where(b => b.ResponseDueAt > after || (b.ResponseDueAt == after && b.Id > lastId)),
            };
        }

        query = order switch
        {
            BookingOrder.SoonestFirst => query.OrderBy(b => b.SlotStart).ThenBy(b => b.Id),
            BookingOrder.LatestFirst => query.OrderByDescending(b => b.SlotStart).ThenByDescending(b => b.Id),
            _ => query.OrderBy(b => b.ResponseDueAt).ThenBy(b => b.Id),
        };

        var rows = await query.AsNoTracking().Take(take + 1).ToListAsync(ct).ConfigureAwait(false);
        if (rows.Count <= take)
        {
            return (rows, null);
        }

        rows.RemoveAt(take);
        var last = rows[^1];
        var sortValue = order == BookingOrder.AnswerDueFirst ? last.ResponseDueAt : last.SlotStart;
        return (rows, new ListCursor(sortValue, last.Id).Encode());
    }

    public async Task<Dictionary<int, ServiceRef>> ServicesAsync(IEnumerable<int> serviceIds, string language,
        CancellationToken ct)
    {
        var ids = serviceIds.Distinct().ToList();
        var services = await db.Set<Service>().AsNoTracking().Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.PublicId, s.NameEn, s.NameNe })
            .ToListAsync(ct).ConfigureAwait(false);
        return services.ToDictionary(s => s.Id,
            s => new ServiceRef(s.PublicId, LocalText.Pick(language, s.NameEn, s.NameNe) ?? s.NameEn));
    }

    /// <summary>Providers as customers see them, with a photo link when the photo passed the virus scan.</summary>
    public async Task<Dictionary<long, ProviderRef>> ProvidersAsync(IEnumerable<long> providerIds,
        CancellationToken ct)
    {
        var ids = providerIds.Distinct().ToList();
        var providers = await db.Set<Provider>().AsNoTracking().Where(p => ids.Contains(p.Id))
            .ToListAsync(ct).ConfigureAwait(false);
        var photoIds = providers.Select(p => p.ProfilePhotoFileId).OfType<long>().ToList();
        var photos = await db.Set<StoredFile>().AsNoTracking()
            .Where(f => photoIds.Contains(f.Id) && f.ScanStatus == FileScanStatus.Clean)
            .ToListAsync(ct).ConfigureAwait(false);
        var links = photos.ToDictionary(f => f.Id, f => files.Link(f).Url);
        return providers.ToDictionary(p => p.Id, p => new ProviderRef(p.PublicId, p.DisplayName, p.Type,
            p.ProfilePhotoFileId is { } photoId ? links.GetValueOrDefault(photoId) : null));
    }

    /// <summary>Municipality name and ward number — all the provider side sees before a job is accepted.</summary>
    public async Task<Dictionary<int, JobArea>> AreasAsync(IEnumerable<int> wardIds, string language,
        CancellationToken ct)
    {
        var ids = wardIds.Distinct().ToList();
        var wards = await (from ward in db.Set<Ward>().AsNoTracking()
                           join municipality in db.Set<Municipality>().AsNoTracking()
                               on ward.MunicipalityId equals municipality.Id
                           where ids.Contains(ward.Id)
                           select new { ward.Id, ward.WardNo, municipality.NameEn, municipality.NameNe })
            .ToListAsync(ct).ConfigureAwait(false);
        return wards.ToDictionary(w => w.Id,
            w => new JobArea(LocalText.Pick(language, w.NameEn, w.NameNe) ?? w.NameEn, w.WardNo));
    }

    /// <summary>First names only: the provider side never sees a customer's full name.</summary>
    public async Task<Dictionary<long, string?>> FirstNamesAsync(IEnumerable<long> userIds, CancellationToken ct)
    {
        var ids = userIds.Distinct().ToList();
        var users = await db.Set<User>().AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName })
            .ToListAsync(ct).ConfigureAwait(false);
        return users.ToDictionary(u => u.Id, u => FirstNameOf(u.FullName));
    }

    public async Task<IReadOnlyList<BookingPhoto>> PhotosAsync(long bookingId, CancellationToken ct) =>
        await (from photo in db.Set<BookingFile>().AsNoTracking()
               join file in db.Set<StoredFile>().AsNoTracking() on photo.FileId equals file.Id
               where photo.BookingId == bookingId
               orderby photo.Id
               select new BookingPhoto(file.PublicId, photo.Kind))
            .ToListAsync(ct).ConfigureAwait(false);

    /// <summary>Who cancelled, why and when; null while the booking is not cancelled.</summary>
    public async Task<CancellationInfo?> CancellationAsync(Booking booking, string language, CancellationToken ct)
    {
        if (booking.Status != BookingStatus.Cancelled || booking.CancelledAt is not { } cancelledAt)
        {
            return null;
        }

        var reason = await db.Set<ReasonCode>().AsNoTracking()
            .Where(r => r.Id == booking.CancelReasonCodeId)
            .Select(r => new { r.LabelEn, r.LabelNe })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return new CancellationInfo(booking.CancelledByRole ?? ActorRoles.System,
            reason is null ? null : LocalText.Pick(language, reason.LabelEn, reason.LabelNe),
            cancelledAt, booking.CancellationFee);
    }

    /// <summary>
    /// The member on each of these bookings (company jobs with a member only): the one currently assigned, or, once
    /// the job is completed, the one whose assignment finished it.
    /// </summary>
    public async Task<Dictionary<long, (long UserId, MemberRef Ref)>> MembersAsync(IEnumerable<long> bookingIds,
        CancellationToken ct)
    {
        var ids = bookingIds.Distinct().ToList();
        var rows = await (from assignment in db.Set<BookingAssignment>().AsNoTracking()
                          join user in db.Set<User>().AsNoTracking() on assignment.MemberUserId equals user.Id
                          where ids.Contains(assignment.BookingId)
                                && (assignment.IsActive || assignment.EndReason == AssignmentEndReason.Completed)
                          select new
                          {
                              assignment.BookingId, assignment.IsActive, AssignmentId = assignment.Id,
                              user.Id, user.PublicId, user.FullName,
                          })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.GroupBy(r => r.BookingId)
            .Select(g => g.OrderByDescending(r => r.IsActive).ThenByDescending(r => r.AssignmentId).First())
            .ToDictionary(r => r.BookingId, r => (r.Id, new MemberRef(r.PublicId, FirstNameOf(r.FullName))));
    }

    public async Task<MemberRef?> MemberOfBookingAsync(long bookingId, CancellationToken ct)
    {
        var members = await MembersAsync([bookingId], ct).ConfigureAwait(false);
        return members.TryGetValue(bookingId, out var member) ? member.Ref : null;
    }

    /// <summary>
    /// The bookings a company member works on: currently assigned to them, or (with <paramref name="includePast"/>)
    /// done or cancelled while theirs. A job moved to someone else disappears from their lists.
    /// </summary>
    public IQueryable<Booking> AssignedToMember(IQueryable<Booking> bookings, long memberUserId, bool includePast) =>
        bookings.Where(b => db.Set<BookingAssignment>().Any(a =>
            a.BookingId == b.Id
            && a.MemberUserId == memberUserId
            && (a.IsActive || (includePast && a.EndReason != AssignmentEndReason.Reassigned))));

    /// <summary>
    /// A cancelled job frees the time it held: its current assignment ends, so the worker or member can be booked
    /// for that slot again.
    /// </summary>
    public async Task EndAssignmentOnCancelAsync(long bookingId, DateTime now, CancellationToken ct)
    {
        var assignment = await db.Set<BookingAssignment>()
            .FirstOrDefaultAsync(a => a.BookingId == bookingId && a.IsActive, ct).ConfigureAwait(false);
        if (assignment is not null)
        {
            assignment.IsActive = false;
            assignment.EndedAt = now;
            assignment.EndReason = AssignmentEndReason.Cancelled;
        }
    }

    /// <summary>Jobs in progress where a member flagged extra work that has no price yet.</summary>
    public IQueryable<Booking> WithOpenExtraWorkFlag(IQueryable<Booking> bookings) =>
        bookings.Where(b => b.Status == BookingStatus.InProgress
                            && db.Set<ExtraWorkFlag>().Any(f => f.BookingId == b.Id && f.ResolvedAt == null));

    /// <summary>
    /// Company jobs accepted but with no team member yet: fixed-price jobs waiting in Assigned, and accepted
    /// inspection or quoted jobs that have no member.
    /// </summary>
    public IQueryable<Booking> WaitingForMember(IQueryable<Booking> bookings) =>
        bookings.Where(b => b.Status == BookingStatus.Assigned
                            || (b.AssignDueAt != null
                                && (b.Status == BookingStatus.Accepted || b.Status == BookingStatus.QuotationApproved)
                                && b.EnRouteAt == null
                                && !db.Set<BookingAssignment>().Any(a => a.BookingId == b.Id && a.IsActive)));

    public Task<string?> PhoneOfAsync(long userId, CancellationToken ct) =>
        db.Set<User>().Where(u => u.Id == userId).Select(u => u.PhoneNumber).FirstOrDefaultAsync(ct);

    internal static string? FirstNameOf(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName)
            ? null
            : fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
}
