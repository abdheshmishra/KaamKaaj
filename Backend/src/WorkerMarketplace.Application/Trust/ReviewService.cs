using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Customer reviews of a provider. The customer can write one review per completed booking, up to 14 days after the
/// job was completed, and never change it. Each review updates the provider's rating; hidden reviews don't count.
/// </summary>
public sealed class ReviewService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    BookingLookups lookups,
    OutboxWriter outbox,
    IOptions<DiscoveryOptions> discovery)
{
    public const int WindowDays = 14;
    public const int MaxPending = 50;
    public const string DuplicateReview = "DUPLICATE_REVIEW";
    public const string WindowClosed = "REVIEW_WINDOW_CLOSED";
    public const string NotAllowed = "REVIEW_NOT_ALLOWED";

    /// <summary>The last moment the booking can be reviewed.</summary>
    public static DateTime DueAt(DateTime completedAt) => completedAt.AddDays(WindowDays);

    /// <summary>
    /// A completed booking within the window. A disputed booking waits for the outcome; one that was refunded can't
    /// be reviewed. (A dispute resolved back to Completed is Completed again.)
    /// </summary>
    public static bool CanReview(Booking booking, DateTime nowUtc) =>
        booking.Status == BookingStatus.Completed && booking.CompletedAt is { } completed
                                                  && nowUtc <= DueAt(completed);

    /// <summary>POST /bookings/{id}/review.</summary>
    public async Task<ReviewWritten> WriteAsync(Guid bookingId, WriteReviewRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var customerId = currentUser.RequireUserId();
        var key = await db.Set<Booking>().AsNoTracking()
                      .Where(b => b.PublicId == bookingId && b.CustomerUserId == customerId)
                      .Select(b => new { b.Id, b.ProviderId })
                      .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                  ?? throw AppException.NotFound();

        Review? review = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);

            // One writer per provider at a time: no double review, and the rating is worked out from all rows.
            await calendar.LockProviderAsync(key.ProviderId, attemptToken).ConfigureAwait(false);
            var booking = await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == key.Id, attemptToken)
                .ConfigureAwait(false);
            EnsureCanReview(booking, clock.UtcNow.UtcDateTime);
            if (await db.Set<Review>().AnyAsync(r => r.BookingId == booking.Id && r.ReviewerUserId == customerId,
                    attemptToken).ConfigureAwait(false))
            {
                throw new AppException(ErrorKind.Conflict, DuplicateReview, "You have already reviewed this job.");
            }

            review = new Review
            {
                BookingId = booking.Id,
                ReviewerUserId = customerId,
                ProviderId = booking.ProviderId,
                MemberUserId = await MemberWhoDidTheJobAsync(booking.Id, attemptToken).ConfigureAwait(false),
                Rating = (byte)input.Rating!.Value,
                Comment = InputText.TrimOrNull(input.Comment),
            };
            db.Set<Review>().Add(review);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await RecalculateRatingAsync(booking.ProviderId, attemptToken).ConfigureAwait(false);
            outbox.Add("review.received",
                new { reviewId = review.PublicId, bookingId = booking.PublicId, rating = review.Rating },
                $"review.received:{review.PublicId}");
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        var written = review!;
        return new ReviewWritten(written.PublicId, bookingId, written.Rating, written.Comment, written.CreatedAt,
            IsHidden: false);
    }

    /// <summary>GET /me/reviews: the reviews the customer wrote, newest first, hidden ones marked.</summary>
    public async Task<BookingPage<MyReview>> MineAsync(string? cursor, int? limit, string language,
        CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        var (page, nextCursor) = await PageAsync(db.Set<Review>().Where(r => r.ReviewerUserId == customerId),
            cursor, limit, ct).ConfigureAwait(false);
        var bookingIds = page.Select(r => r.BookingId).ToList();
        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(bookings.Values.Select(b => b.ServiceId), language, ct)
            .ConfigureAwait(false);
        var providers = await lookups.ProvidersAsync(page.Select(r => r.ProviderId), ct).ConfigureAwait(false);
        var replies = await RepliesAsync(page.Select(r => r.Id), ct).ConfigureAwait(false);
        var items = page.Select(r =>
        {
            var booking = bookings[r.BookingId];
            return new MyReview(r.PublicId,
                new ReviewedBooking(booking.PublicId, booking.BookingNumber, booking.SlotStart),
                providers[r.ProviderId], services[booking.ServiceId], r.Rating, r.Comment, r.CreatedAt,
                r.HiddenAt is not null, replies.GetValueOrDefault(r.Id));
        }).ToList();
        return new BookingPage<MyReview>(items, nextCursor);
    }

    /// <summary>GET /me/reviews/pending: completed bookings still waiting for a review, the soonest due first.</summary>
    public async Task<PendingReviews> PendingAsync(string language, CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        var earliest = clock.UtcNow.UtcDateTime.AddDays(-WindowDays);
        var bookings = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.CustomerUserId == customerId && b.Status == BookingStatus.Completed
                        && b.CompletedAt != null && b.CompletedAt >= earliest
                        && !db.Set<Review>().Any(r => r.BookingId == b.Id && r.ReviewerUserId == customerId))
            .OrderBy(b => b.CompletedAt).ThenBy(b => b.Id)
            .Take(MaxPending)
            .ToListAsync(ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(bookings.Select(b => b.ServiceId), language, ct)
            .ConfigureAwait(false);
        var providers = await lookups.ProvidersAsync(bookings.Select(b => b.ProviderId), ct).ConfigureAwait(false);
        return new PendingReviews(bookings.Select(b => new PendingReview(b.PublicId, b.BookingNumber,
            providers[b.ProviderId], services[b.ServiceId], b.CompletedAt!.Value, DueAt(b.CompletedAt.Value))).ToList());
    }

    /// <summary>
    /// GET /providers/{id}/reviews: an approved provider's visible reviews, newest first. Reviewers by first name;
    /// a company's member is never named.
    /// </summary>
    public async Task<PublicReviewPage> PublicAsync(Guid providerId, string? cursor, int? limit, string language,
        CancellationToken ct)
    {
        var provider = await db.Set<Provider>().AsNoTracking()
                           .FirstOrDefaultAsync(p => p.PublicId == providerId && p.Status == ProviderStatus.Approved,
                               ct).ConfigureAwait(false)
                       ?? throw AppException.NotFound();
        var visible = db.Set<Review>().Where(r => r.ProviderId == provider.Id && r.HiddenAt == null);
        var (page, nextCursor) = await PageAsync(visible, cursor, limit, ct).ConfigureAwait(false);
        var bookingIds = page.Select(r => r.BookingId).ToList();
        var serviceOf = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.ServiceId, ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(serviceOf.Values, language, ct).ConfigureAwait(false);
        var names = await lookups.FirstNamesAsync(page.Select(r => r.ReviewerUserId), ct).ConfigureAwait(false);
        var replies = await RepliesAsync(page.Select(r => r.Id), ct).ConfigureAwait(false);
        var items = page.Select(r => new PublicReview(r.Rating, r.Comment, names.GetValueOrDefault(r.ReviewerUserId),
                services[serviceOf[r.BookingId]].Name, r.CreatedAt, replies.GetValueOrDefault(r.Id)))
            .ToList();
        var isNew = provider.RatingCount < discovery.Value.NewProviderReviewThreshold;
        return new PublicReviewPage(new RatingSummary(isNew ? null : provider.RatingAverage, provider.RatingCount),
            items, nextCursor);
    }

    /// <summary>Which of these bookings the customer has reviewed already.</summary>
    public async Task<HashSet<long>> ReviewedAsync(long customerId, IEnumerable<long> bookingIds,
        CancellationToken ct)
    {
        var ids = bookingIds.Distinct().ToList();
        var reviewed = await db.Set<Review>().AsNoTracking()
            .Where(r => r.ReviewerUserId == customerId && ids.Contains(r.BookingId))
            .Select(r => r.BookingId).ToListAsync(ct).ConfigureAwait(false);
        return [.. reviewed];
    }

    /// <summary>
    /// The provider's average and count from its visible reviews, rounded to two places. Called whenever a review is
    /// added, hidden or shown again.
    /// </summary>
    public async Task RecalculateRatingAsync(long providerId, CancellationToken ct)
    {
        var ratings = await db.Set<Review>().AsNoTracking()
            .Where(r => r.ProviderId == providerId && r.HiddenAt == null)
            .Select(r => (int)r.Rating).ToListAsync(ct).ConfigureAwait(false);
        var provider = await db.Set<Provider>().FirstAsync(p => p.Id == providerId, ct).ConfigureAwait(false);
        provider.RatingCount = ratings.Count;
        provider.RatingAverage = ratings.Count == 0
            ? null
            : Math.Round((decimal)ratings.Sum() / ratings.Count, 2, MidpointRounding.AwayFromZero);
    }

    private static void EnsureCanReview(Booking booking, DateTime now)
    {
        if (CanReview(booking, now))
        {
            return;
        }

        if (booking.Status == BookingStatus.Completed)
        {
            throw new AppException(ErrorKind.BusinessRule, WindowClosed,
                $"Reviews can be written up to {WindowDays} days after the job was completed.");
        }

        throw new AppException(ErrorKind.BusinessRule, NotAllowed, booking.Status == BookingStatus.Disputed
            ? "You can review this job once the problem you reported is settled."
            : "You can review a job once it is completed.");
    }

    /// <summary>The company member whose assignment finished the job; none for an individual worker's job.</summary>
    private async Task<long?> MemberWhoDidTheJobAsync(long bookingId, CancellationToken ct) =>
        await db.Set<BookingAssignment>().AsNoTracking()
            .Where(a => a.BookingId == bookingId && a.EndReason == AssignmentEndReason.Completed)
            .OrderByDescending(a => a.Id)
            .Select(a => a.MemberUserId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);

    /// <summary>Visible replies only.</summary>
    private async Task<Dictionary<long, ReviewReplyView>> RepliesAsync(IEnumerable<long> reviewIds,
        CancellationToken ct)
    {
        var ids = reviewIds.ToList();
        return await db.Set<ReviewReply>().AsNoTracking()
            .Where(r => ids.Contains(r.ReviewId) && r.HiddenAt == null)
            .ToDictionaryAsync(r => r.ReviewId, r => new ReviewReplyView(r.Body, r.CreatedAt), ct)
            .ConfigureAwait(false);
    }

    /// <summary>Newest first, continuing after the last review sent.</summary>
    internal static async Task<(List<Review> Page, string? NextCursor)> PageAsync(IQueryable<Review> query,
        string? cursorText, int? limit, CancellationToken ct)
    {
        var cursor = ListCursor.Decode(cursorText);
        var take = ListCursor.Limit(limit);
        if (cursor is { SortValue: { } before })
        {
            var lastId = cursor.LastId;
            query = query.Where(r => r.CreatedAt < before || (r.CreatedAt == before && r.Id < lastId));
        }

        var rows = await query.AsNoTracking().OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(take + 1).ToListAsync(ct).ConfigureAwait(false);
        if (rows.Count <= take)
        {
            return (rows, null);
        }

        rows.RemoveAt(take);
        var last = rows[^1];
        return (rows, new ListCursor(last.CreatedAt, last.Id).Encode());
    }
}
