using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust.Contracts;

/// <summary>POST /cases. <c>Dispute</c> does the same as reporting a problem on the booking.</summary>
public sealed record RaiseCaseRequest(
    string? Type,
    Guid? BookingId,
    string? CategoryCode,
    string? Description,
    IReadOnlyList<Guid>? UploadIds);

/// <summary>POST /cases/{id}/messages: text, photos or both.</summary>
public sealed record CaseMessageRequest(string? Body, IReadOnlyList<Guid>? UploadIds);

/// <summary>The booking a case is about, as the list shows it.</summary>
public sealed record CaseBookingRef(Guid PublicId, string BookingNumber, string ServiceName, BookingStatus Status);

public sealed record CaseCategory(string Code, string Label);

/// <summary>Answer to POST /cases.</summary>
public sealed record CaseRaised(
    Guid PublicId,
    string CaseNumber,
    CaseType Type,
    CaseStatus Status,
    DateTime FirstResponseDueAtUtc,
    CaseBookingRef? Booking);

/// <summary><c>Raised</c> by the caller or <c>AboutMe</c> (the caller is the other side of the booking).</summary>
public sealed record CaseListItem(
    Guid PublicId,
    string CaseNumber,
    CaseType Type,
    CaseStatus Status,
    string Side,
    CaseCategory? Category,
    CaseBookingRef? Booking,
    DateTime CreatedAtUtc,
    DateTime LastUpdateAtUtc);

public sealed record CasePhoto(Guid FileId, string Url, DateTime ExpiresAtUtc);

/// <summary>A message both sides can read. <c>AuthorRole</c>: <c>You</c>, <c>OtherParty</c> or <c>SupportTeam</c>.</summary>
public sealed record CaseMessageView(Guid MessageId, string AuthorRole, string? Body, CasePhoto? Photo,
    DateTime CreatedAtUtc);

public sealed record CaseTimelineEntry(CaseStatus Status, DateTime AtUtc);

/// <summary>GET /cases/{id}. Internal notes and staff names are never included.</summary>
public sealed record CaseDetail(
    Guid PublicId,
    string CaseNumber,
    CaseType Type,
    CaseStatus Status,
    string Side,
    CaseCategory? Category,
    CaseBookingRef? Booking,
    DateTime CreatedAtUtc,
    DateTime FirstResponseDueAtUtc,
    DateTime? InfoRequestDueAtUtc,
    int PhotoCount,
    IReadOnlyList<CaseMessageView> Messages,
    IReadOnlyList<CaseTimelineEntry> Timeline);

public sealed record CaseMessagesAdded(IReadOnlyList<CaseMessageView> Items);

/// <summary>GET /cases/categories: the problems a booking case can be about, and the topics of a support contact.</summary>
public sealed record CaseCategories(IReadOnlyList<CaseCategory> Booking, IReadOnlyList<CaseCategory> ContactSupport);
