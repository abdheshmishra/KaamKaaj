using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Trust.Contracts;

/// <summary>POST /bookings/{id}/review: 1 to 5 stars and an optional comment (up to 1000 characters).</summary>
public sealed record WriteReviewRequest(int? Rating, string? Comment);

/// <summary>The review just written.</summary>
public sealed record ReviewWritten(Guid ReviewId, Guid BookingId, int Rating, string? Comment, DateTime CreatedAtUtc,
    bool IsHidden);

/// <summary>The provider's public answer. Hidden replies are never sent.</summary>
public sealed record ReviewReplyView(string Body, DateTime CreatedAtUtc);

/// <summary>The booking a review is about, as the customer's list shows it.</summary>
public sealed record ReviewedBooking(Guid PublicId, string BookingNumber, DateTime SlotStartUtc);

/// <summary>
/// One review the customer wrote. <c>isHidden</c> says a moderator took it off the provider's profile; no reason is
/// given (F-10).
/// </summary>
public sealed record MyReview(Guid ReviewId, ReviewedBooking Booking, ProviderRef Provider, ServiceRef Service,
    int Rating, string? Comment, DateTime CreatedAtUtc, bool IsHidden, ReviewReplyView? Reply);

/// <summary>A completed booking the customer can still review, and until when.</summary>
public sealed record PendingReview(Guid BookingId, string BookingNumber, ProviderRef Provider, ServiceRef Service,
    DateTime CompletedAtUtc, DateTime ReviewDueAtUtc);

public sealed record PendingReviews(IReadOnlyList<PendingReview> Items);

/// <summary>
/// The provider's rating. <c>ratingAverage</c> is null while the provider has fewer reviews than the "new provider"
/// line (3), the same rule as search and the profile.
/// </summary>
public sealed record RatingSummary(decimal? RatingAverage, int RatingCount);

/// <summary>One public review: the reviewer's first name only; company reviews never name the member.</summary>
public sealed record PublicReview(int Rating, string? Comment, string? ReviewerFirstName, string ServiceName,
    DateTime CreatedAtUtc, ReviewReplyView? Reply);

public sealed record PublicReviewPage(RatingSummary Summary, IReadOnlyList<PublicReview> Items, string? NextCursor);

/// <summary>POST /provider/reviews/{id}/reply: the public answer, 2 to 500 characters.</summary>
public sealed record ReplyToReviewRequest(string? Body);

/// <summary>The reply just posted.</summary>
public sealed record ReplyPosted(Guid ReviewId, string Body, DateTime CreatedAtUtc);

/// <summary>
/// The provider's own reply as the provider sees it: also when a moderator hid it, with the reason where one was
/// given.
/// </summary>
public sealed record ProviderReplyView(string Body, DateTime CreatedAtUtc, bool IsHidden, string? HiddenReasonLabel);

/// <summary>
/// Visible reviews only: the average (null below the "new provider" line, as everywhere else), the count and how
/// many of each star.
/// </summary>
public sealed record ProviderReviewSummary(decimal? RatingAverage, int RatingCount,
    IReadOnlyDictionary<string, int> Distribution);

/// <summary>
/// One review received. Customers by first name only. <c>member</c> (who did the job) is filled for company admins
/// only. A hidden review keeps its stars but not its comment.
/// </summary>
public sealed record ProviderReview(Guid ReviewId, int Rating, string? Comment, string? CustomerFirstName,
    ServiceRef Service, DateTime CreatedAtUtc, Guid BookingId, string BookingNumber, MemberRef? Member,
    bool IsHidden, ProviderReplyView? Reply, IReadOnlyList<string> AllowedActions);

/// <summary>
/// GET /provider/reviews. <c>scope</c> is "provider" (individual worker), "company" (company admin) or "member"
/// (a company member: only reviews of their own jobs, and the summary covers only those).
/// </summary>
public sealed record ProviderReviewPage(string Scope, string ProviderName, ProviderReviewSummary Summary,
    IReadOnlyList<ProviderReview> Items, string? NextCursor);
