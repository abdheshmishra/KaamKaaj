using System.Text;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Review moderation (API §10, step 10.4, D-118): list, search, a review with its moderation history, hide / show a
/// review (the provider's rating is recalculated without hidden ones) and hide / show a provider reply. Text is never
/// changed. Reviews have no row-version column (the table only allows its hidden columns to change), so the ETag is
/// made from the hidden state of the review and its reply.
/// </summary>
public sealed class ReviewModerationService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    AuditTrail audit,
    ReviewService reviews)
{
    private const string EntityName = nameof(Review);

    private static readonly string[] Actions = ["review.hide", "review.unhide", "review-reply.hide", "review-reply.unhide"];

    // ---------- list and search ----------

    public Task<AdminReviewList> ListAsync(AdminReviewFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var query = db.Set<Review>().AsNoTracking();
        query = filter.Status switch
        {
            "Visible" => query.Where(r => r.HiddenAt == null),
            "Hidden" => query.Where(r => r.HiddenAt != null),
            _ => query,
        };
        query = filter.ReplyStatus switch
        {
            "None" => query.Where(r => !db.Set<ReviewReply>().Any(x => x.ReviewId == r.Id)),
            "Visible" => query.Where(r => db.Set<ReviewReply>().Any(x => x.ReviewId == r.Id && x.HiddenAt == null)),
            "Hidden" => query.Where(r => db.Set<ReviewReply>().Any(x => x.ReviewId == r.Id && x.HiddenAt != null)),
            _ => query,
        };
        if (filter.Rating is { } rating)
        {
            query = query.Where(r => r.Rating == rating);
        }

        if (filter.ProviderId is { } providerKey)
        {
            query = query.Where(r => db.Set<Provider>().Any(p => p.Id == r.ProviderId && p.PublicId == providerKey));
        }

        if (filter.From is { } from)
        {
            var start = NepalCalendar.StartOfDayUtc(from);
            query = query.Where(r => r.CreatedAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = NepalCalendar.StartOfDayUtc(to.AddDays(1));
            query = query.Where(r => r.CreatedAt < end);
        }

        return PageAsync(query, filter.Page, filter.PageSize, ct);
    }

    /// <summary>POST /admin/reviews/search: comment text, provider or customer name, booking number.</summary>
    public Task<AdminReviewList> SearchAsync(AdminReviewSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = request.Q!.Trim();
        var number = text.ToUpperInvariant();
        var query = db.Set<Review>().AsNoTracking().Where(r =>
            (r.Comment != null && r.Comment.Contains(text))
            || db.Set<Provider>().Any(p => p.Id == r.ProviderId && p.DisplayName.Contains(text))
            || db.Set<User>().Any(u => u.Id == r.ReviewerUserId && u.FullName != null && u.FullName.Contains(text))
            || db.Set<Booking>().Any(b => b.Id == r.BookingId && b.BookingNumber.Contains(number)));
        var statuses = request.Filters?.Status ?? [];
        if (statuses.Count == 1)
        {
            query = statuses[0] == "Hidden" ? query.Where(r => r.HiddenAt != null) : query.Where(r => r.HiddenAt == null);
        }

        return PageAsync(query, request.Page ?? 1, request.PageSize ?? 20, ct);
    }

    private async Task<AdminReviewList> PageAsync(IQueryable<Review> query, int page, int size, CancellationToken ct)
    {
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var rows = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(r => new
            {
                r.PublicId, r.CreatedAt, r.Rating, r.Comment, r.HiddenAt,
                Provider = db.Set<Provider>().Where(p => p.Id == r.ProviderId).Select(p => p.DisplayName).FirstOrDefault(),
                Member = db.Set<User>().Where(u => u.Id == r.MemberUserId).Select(u => u.FullName).FirstOrDefault(),
                Customer = db.Set<User>().Where(u => u.Id == r.ReviewerUserId).Select(u => u.FullName).FirstOrDefault(),
                Number = db.Set<Booking>().Where(b => b.Id == r.BookingId).Select(b => b.BookingNumber).FirstOrDefault(),
                Reply = db.Set<ReviewReply>().Where(x => x.ReviewId == r.Id).Select(x => new { x.HiddenAt }).FirstOrDefault(),
            })
            .ToListAsync(ct).ConfigureAwait(false);
        var items = rows.Select(r => new AdminReviewItem(r.PublicId, r.CreatedAt, r.Provider ?? "",
            AdminBookingService.ShortName(r.Member), AdminBookingService.ShortName(r.Customer), r.Rating, r.Comment,
            r.Reply is null ? null : new AdminReplyState(r.Reply.HiddenAt is null ? "Visible" : "Hidden"),
            r.HiddenAt is null ? "Visible" : "Hidden", r.Number ?? "")).ToList();
        return new AdminReviewList(items, page, size, total);
    }

    // ---------- detail ----------

    public async Task<AdminReviewDetail> DetailAsync(Guid reviewId, CancellationToken ct)
    {
        var review = await FindAsync(reviewId, ct).ConfigureAwait(false);
        var reply = await ReplyAsync(review.Id, ct).ConfigureAwait(false);
        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == review.ProviderId)
            .Select(p => new { p.PublicId, p.DisplayName, p.RatingAverage, p.RatingCount }).FirstAsync(ct).ConfigureAwait(false);
        var booking = await db.Set<Booking>().AsNoTracking().Where(b => b.Id == review.BookingId)
            .Select(b => new { b.PublicId, b.BookingNumber }).FirstAsync(ct).ConfigureAwait(false);
        var names = await db.Set<User>().AsNoTracking()
            .Where(u => u.Id == review.ReviewerUserId || u.Id == review.MemberUserId)
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct).ConfigureAwait(false);
        var key = review.PublicId.ToString();
        var history = await (from a in db.Set<AuditLog>().AsNoTracking()
                             where a.EntityType == EntityName && a.EntityId == key && Actions.Contains(a.Action)
                             orderby a.OccurredAt, a.Id
                             select new AdminModerationEntry(
                                 a.Action,
                                 db.Set<User>().Where(u => u.Id == a.ActorUserId).Select(u => u.FullName ?? u.Email).FirstOrDefault(),
                                 db.Set<ReasonCode>().Where(c => c.Id == a.ReasonCodeId).Select(c => c.LabelEn).FirstOrDefault(),
                                 a.Note,
                                 a.OccurredAt))
            .ToListAsync(ct).ConfigureAwait(false);
        return new AdminReviewDetail(review.PublicId, review.Rating, review.Comment, review.CreatedAt,
            review.HiddenAt is null ? "Visible" : "Hidden", await LabelAsync(review.HiddenReasonCodeId, ct).ConfigureAwait(false),
            provider.PublicId, provider.DisplayName,
            review.MemberUserId is { } member ? AdminBookingService.ShortName(names.GetValueOrDefault(member)) : null,
            AdminBookingService.ShortName(names.GetValueOrDefault(review.ReviewerUserId)),
            booking.PublicId, booking.BookingNumber,
            reply is null ? null : new AdminReviewReply(reply.Body, reply.CreatedAt, reply.HiddenAt is null ? "Visible" : "Hidden",
                await LabelAsync(reply.HiddenReasonCodeId, ct).ConfigureAwait(false)),
            new AdminRatingSummary(provider.RatingAverage, provider.RatingCount), history, ETagOf(review, reply));
    }

    // ---------- actions ----------

    public Task<AdminReviewHidden> HideAsync(Guid reviewId, string? ifMatch, AdminReviewActionRequest input,
        CancellationToken ct) =>
        SetReviewAsync(reviewId, ifMatch, input, hide: true, ct);

    public Task<AdminReviewHidden> UnhideAsync(Guid reviewId, string? ifMatch, AdminReviewActionRequest input,
        CancellationToken ct) =>
        SetReviewAsync(reviewId, ifMatch, input, hide: false, ct);

    public Task<AdminReplyHidden> HideReplyAsync(Guid reviewId, string? ifMatch, AdminReviewActionRequest input,
        CancellationToken ct) =>
        SetReplyAsync(reviewId, ifMatch, input, hide: true, ct);

    public Task<AdminReplyHidden> UnhideReplyAsync(Guid reviewId, string? ifMatch, AdminReviewActionRequest input,
        CancellationToken ct) =>
        SetReplyAsync(reviewId, ifMatch, input, hide: false, ct);

    private async Task<AdminReviewHidden> SetReviewAsync(Guid reviewId, string? ifMatch, AdminReviewActionRequest input,
        bool hide, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var review = await FindAsync(reviewId, ct).ConfigureAwait(false);
        var reply = await ReplyAsync(review.Id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, ETagOf(review, reply));
        var reason = hide ? await AdminPeople.ReasonAsync(db, ReasonLists.ReviewHide, input.Reason!.Code, ct).ConfigureAwait(false) : null;
        var staffId = currentUser.RequireUserId();
        var now = clock.UtcNow.UtcDateTime;
        AdminRatingSummary? rating = null;
        await InTransactionAsync(async token =>
        {
            var changed = hide
                ? await db.Set<Review>().Where(r => r.Id == review.Id && r.HiddenAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.HiddenAt, now).SetProperty(r => r.HiddenByUserId, staffId)
                        .SetProperty(r => r.HiddenReasonCodeId, reason!.Id), token).ConfigureAwait(false)
                : await db.Set<Review>().Where(r => r.Id == review.Id && r.HiddenAt != null)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.HiddenAt, (DateTime?)null)
                        .SetProperty(r => r.HiddenByUserId, (long?)null)
                        .SetProperty(r => r.HiddenReasonCodeId, (int?)null), token).ConfigureAwait(false);
            if (changed == 0)
            {
                throw AlreadyInState(hide ? "This review is already hidden." : "This review is already shown.");
            }

            await reviews.RecalculateRatingAsync(review.ProviderId, token).ConfigureAwait(false);
            var provider = await db.Set<Provider>().FirstAsync(p => p.Id == review.ProviderId, token).ConfigureAwait(false);
            rating = new AdminRatingSummary(provider.RatingAverage, provider.RatingCount);
            Audit(hide ? "review.hide" : "review.unhide", review, staffId, reason, input.Reason!.Text!.Trim(),
                new { status = hide ? "Hidden" : "Visible", providerRating = rating });
        }, ct).ConfigureAwait(false);
        return new AdminReviewHidden(hide ? "Hidden" : "Visible", rating!);
    }

    private async Task<AdminReplyHidden> SetReplyAsync(Guid reviewId, string? ifMatch, AdminReviewActionRequest input,
        bool hide, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var review = await FindAsync(reviewId, ct).ConfigureAwait(false);
        var reply = await ReplyAsync(review.Id, ct).ConfigureAwait(false)
                    ?? throw new AppException(ErrorKind.NotFound, "REPLY_NOT_FOUND", "This review has no provider reply.");
        Concurrency.Require(ifMatch, ETagOf(review, reply));
        var reason = hide ? await AdminPeople.ReasonAsync(db, ReasonLists.ReviewHide, input.Reason!.Code, ct).ConfigureAwait(false) : null;
        var staffId = currentUser.RequireUserId();
        var now = clock.UtcNow.UtcDateTime;
        await InTransactionAsync(async token =>
        {
            var changed = hide
                ? await db.Set<ReviewReply>().Where(r => r.Id == reply.Id && r.HiddenAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.HiddenAt, now).SetProperty(r => r.HiddenByUserId, staffId)
                        .SetProperty(r => r.HiddenReasonCodeId, reason!.Id), token).ConfigureAwait(false)
                : await db.Set<ReviewReply>().Where(r => r.Id == reply.Id && r.HiddenAt != null)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.HiddenAt, (DateTime?)null)
                        .SetProperty(r => r.HiddenByUserId, (long?)null)
                        .SetProperty(r => r.HiddenReasonCodeId, (int?)null), token).ConfigureAwait(false);
            if (changed == 0)
            {
                throw AlreadyInState(hide ? "This reply is already hidden." : "This reply is already shown.");
            }

            Audit(hide ? "review-reply.hide" : "review-reply.unhide", review, staffId, reason, input.Reason!.Text!.Trim(),
                new { replyStatus = hide ? "Hidden" : "Visible" });
        }, ct).ConfigureAwait(false);
        return new AdminReplyHidden(hide ? "Hidden" : "Visible");
    }

    private void Audit(string action, Review review, long staffId, ReasonCode? reason, string note, object after)
    {
        audit.Add(action, EntityName, review.PublicId.ToString(), staffId, currentUser.StaffRole(), after: after, note: note,
            reasonCodeId: reason?.Id);
    }

    // ---------- helpers ----------

    private async Task<Review> FindAsync(Guid reviewId, CancellationToken ct) =>
        await db.Set<Review>().AsNoTracking().FirstOrDefaultAsync(r => r.PublicId == reviewId, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private Task<ReviewReply?> ReplyAsync(long reviewId, CancellationToken ct) =>
        db.Set<ReviewReply>().AsNoTracking().FirstOrDefaultAsync(r => r.ReviewId == reviewId, ct);

    private async Task<string?> LabelAsync(int? reasonId, CancellationToken ct) =>
        reasonId is null
            ? null
            : await db.Set<ReasonCode>().AsNoTracking().Where(c => c.Id == reasonId).Select(c => c.LabelEn)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);

    /// <summary>The review's and reply's hidden state, as an opaque tag.</summary>
    internal static string ETagOf(Review review, ReviewReply? reply) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"{review.Id}:{review.HiddenAt?.Ticks ?? 0}:{reply?.Id ?? 0}:{reply?.HiddenAt?.Ticks ?? 0}"));

    private static AppException AlreadyInState(string message) =>
        new(ErrorKind.Conflict, ErrorCodes.AlreadyInState, message);

    private async Task InTransactionAsync(Func<CancellationToken, Task> step, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await step(token).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
