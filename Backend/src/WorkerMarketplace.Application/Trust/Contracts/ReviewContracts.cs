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
