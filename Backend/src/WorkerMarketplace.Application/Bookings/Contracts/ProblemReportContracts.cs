using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>
/// POST /bookings/{id}/report-problem: a reason from the <c>problem-report</c> list, what went wrong, and up to 5
/// photos uploaded as case evidence.
/// </summary>
public sealed record ReportProblemRequest(string? CategoryCode, string? Description, IReadOnlyList<Guid>? UploadIds);

/// <summary>The booking, now <c>Disputed</c>, and the case the support team works on.</summary>
public sealed record ProblemReported(
    Guid PublicId,
    string BookingNumber,
    BookingType BookingType,
    BookingStatus Status,
    CaseReference Case,
    IReadOnlyList<string> AllowedActions);

public sealed record CaseReference(Guid PublicId, string CaseNumber);
