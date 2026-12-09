using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Contracts;

/// <summary>POST /job-requests: a customer asks for prices.</summary>
public sealed record CreateJobRequestRequest(
    Guid? ServiceId,
    string? Description,
    IReadOnlyList<Guid>? UploadIds,
    Guid? AddressId,
    DateTime? PreferredFromUtc,
    DateTime? PreferredToUtc,
    string? PreferredTimeOfDay,
    decimal? BudgetMin,
    decimal? BudgetMax);

/// <summary><c>invitedCount</c> can be 0 when no provider can take the job.</summary>
public sealed record JobRequestCreated(Guid PublicId, JobRequestStatus Status, DateTime ExpiresAtUtc, int InvitedCount);

/// <summary>POST /job-requests/{id}/cancel. The note is optional.</summary>
public sealed record CancelJobRequestRequest(string? Note);

public sealed record JobRequestCancelled(Guid PublicId, JobRequestStatus Status, IReadOnlyList<string> AllowedActions);

/// <summary>One row in the customer's list of requests.</summary>
public sealed record JobRequestListItem(
    Guid PublicId,
    JobRequestStatus Status,
    ServiceRef Service,
    DateTime ExpiresAtUtc,
    int QuotesCount,
    int InspectionOffersCount,
    Guid? BookedBookingId);

public sealed record JobRequestList(IReadOnlyList<JobRequestListItem> Items, string? NextCursor);
