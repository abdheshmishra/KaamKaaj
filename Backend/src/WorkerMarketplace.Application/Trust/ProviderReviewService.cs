using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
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
/// Reviews from the provider's side (P-19, P-24): the list of reviews received and one public reply per review.
/// An individual worker sees their own reviews; a company admin sees the company's, with the member who did each
/// job; a company member sees only reviews of their own jobs, never hidden ones, and can't reply.
/// </summary>
public sealed class ProviderReviewService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IBookingCalendar calendar,
    BookingLookups lookups,
    CurrentProviderLookup providers,
    IOptions<DiscoveryOptions> discovery)
{
    public const string ReplyAction = "reply";
    public const string ReplyExists = "REPLY_EXISTS";
    public const string ReplyNotAllowed = "REPLY_NOT_ALLOWED";

    /// <summary>GET /provider/reviews: newest first.</summary>
    public async Task<ProviderReviewPage> ListAsync(string? cursor, int? limit, string language, CancellationToken ct)
    {
        var (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        var caller = BookingCallers.Of(membership, currentUser);
        var isMember = caller == BookingCaller.CompanyMember;

        var scoped = db.Set<Review>().Where(r => r.ProviderId == provider.Id);
        if (isMember)
        {
            var me = membership!.UserId;
            scoped = scoped.Where(r => r.MemberUserId == me && r.HiddenAt == null);
        }

        var (page, nextCursor) = await ReviewService.PageAsync(scoped, cursor, limit, ct).ConfigureAwait(false);
        var bookingIds = page.Select(r => r.BookingId).ToList();
        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .Select(b => new { b.Id, b.PublicId, b.BookingNumber, b.ServiceId })
            .ToDictionaryAsync(b => b.Id, ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(bookings.Values.Select(b => b.ServiceId), language, ct)
            .ConfigureAwait(false);
        var customers = await lookups.FirstNamesAsync(page.Select(r => r.ReviewerUserId), ct).ConfigureAwait(false);
        var replies = await RepliesAsync(page.Select(r => r.Id), language, ct).ConfigureAwait(false);
        var members = caller == BookingCaller.CompanyAdmin
            ? await MembersAsync(page.Select(r => r.MemberUserId), ct).ConfigureAwait(false)
            : [];
        var canReply = caller is BookingCaller.IndividualWorker or BookingCaller.CompanyAdmin;

        var items = page.Select(r =>
        {
            var booking = bookings[r.BookingId];
            var isHidden = r.HiddenAt is not null;
            var reply = replies.GetValueOrDefault(r.Id);
            if (isMember && reply is { IsHidden: true })
            {
                reply = null;
            }

            var actions = canReply && !isHidden && !replies.ContainsKey(r.Id) ? new[] { ReplyAction } : [];
            return new ProviderReview(r.PublicId, r.Rating, isHidden ? null : r.Comment,
                customers.GetValueOrDefault(r.ReviewerUserId), services[booking.ServiceId], r.CreatedAt,
                booking.PublicId, booking.BookingNumber,
                r.MemberUserId is { } memberId ? members.GetValueOrDefault(memberId) : null,
                isHidden, reply, actions);
        }).ToList();

        var summary = await SummaryAsync(provider, isMember ? membership!.UserId : null, ct).ConfigureAwait(false);
        var scope = caller switch
        {
            BookingCaller.CompanyAdmin => "company",
            BookingCaller.CompanyMember => "member",
            _ => "provider",
        };
        return new ProviderReviewPage(scope, provider.DisplayName, summary, items, nextCursor);
    }

    /// <summary>POST /provider/reviews/{id}/reply: one public reply, never changed afterwards.</summary>
    public async Task<ReplyPosted> ReplyAsync(Guid reviewId, ReplyToReviewRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var authorId = currentUser.RequireUserId();
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var key = await db.Set<Review>().AsNoTracking()
                      .Where(r => r.PublicId == reviewId && r.ProviderId == provider.Id)
                      .Select(r => new { r.Id, r.HiddenAt })
                      .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                  ?? throw AppException.NotFound();
        if (key.HiddenAt is not null)
        {
            throw new AppException(ErrorKind.BusinessRule, ReplyNotAllowed,
                "This review was hidden by our team, so it can't be answered.");
        }

        ReviewReply? reply = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);

            // One writer per provider at a time, so two replies sent together don't both pass the check.
            await calendar.LockProviderAsync(provider.Id, attemptToken).ConfigureAwait(false);
            if (await db.Set<ReviewReply>().AnyAsync(r => r.ReviewId == key.Id, attemptToken).ConfigureAwait(false))
            {
                throw new AppException(ErrorKind.Conflict, ReplyExists, "You have already replied to this review.");
            }

            reply = new ReviewReply { ReviewId = key.Id, AuthorUserId = authorId, Body = input.Body!.Trim() };
            db.Set<ReviewReply>().Add(reply);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new ReplyPosted(reviewId, reply!.Body, reply.CreatedAt);
    }

    /// <summary>
    /// Worked out from the visible reviews themselves (the same rule as the stored rating customers see); a member
    /// gets figures for their own jobs only.
    /// </summary>
    private async Task<ProviderReviewSummary> SummaryAsync(Provider provider, long? memberUserId,
        CancellationToken ct)
    {
        var visible = db.Set<Review>().AsNoTracking().Where(r => r.ProviderId == provider.Id && r.HiddenAt == null);
        if (memberUserId is { } member)
        {
            visible = visible.Where(r => r.MemberUserId == member);
        }

        var counts = await visible.GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(ct).ConfigureAwait(false);
        var distribution = Enumerable.Range(1, 5).Reverse().ToDictionary(stars => stars.ToString(
                System.Globalization.CultureInfo.InvariantCulture),
            stars => counts.FirstOrDefault(c => c.Rating == stars)?.Count ?? 0);

        var count = counts.Sum(c => c.Count);
        decimal? average = count == 0
            ? null
            : Math.Round((decimal)counts.Sum(c => c.Rating * c.Count) / count, 2, MidpointRounding.AwayFromZero);
        var isNew = count < discovery.Value.NewProviderReviewThreshold;
        return new ProviderReviewSummary(isNew ? null : average, count, distribution);
    }

    /// <summary>Replies to these reviews, hidden ones too (marked, with the reason label where given).</summary>
    private async Task<Dictionary<long, ProviderReplyView>> RepliesAsync(IEnumerable<long> reviewIds,
        string language, CancellationToken ct)
    {
        var ids = reviewIds.ToList();
        var rows = await (from reply in db.Set<ReviewReply>().AsNoTracking()
                          join reason in db.Set<ReasonCode>().AsNoTracking()
                              on reply.HiddenReasonCodeId equals reason.Id into reasons
                          from reason in reasons.DefaultIfEmpty()
                          where ids.Contains(reply.ReviewId)
                          select new
                          {
                              reply.ReviewId, reply.Body, reply.CreatedAt, reply.HiddenAt,
                              LabelEn = reason == null ? null : reason.LabelEn,
                              LabelNe = reason == null ? null : reason.LabelNe,
                          })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.ToDictionary(r => r.ReviewId, r => new ProviderReplyView(r.Body, r.CreatedAt,
            r.HiddenAt is not null,
            r.HiddenAt is null || r.LabelEn is null ? null : LocalText.Pick(language, r.LabelEn, r.LabelNe)));
    }

    /// <summary>The company members named on these reviews, by first name (company admins only).</summary>
    private async Task<Dictionary<long, MemberRef>> MembersAsync(IEnumerable<long?> memberUserIds,
        CancellationToken ct)
    {
        var ids = memberUserIds.OfType<long>().Distinct().ToList();
        var users = await db.Set<User>().AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.PublicId, u.FullName })
            .ToListAsync(ct).ConfigureAwait(false);
        return users.ToDictionary(u => u.Id, u => new MemberRef(u.PublicId, BookingLookups.FirstNameOf(u.FullName)));
    }
}
