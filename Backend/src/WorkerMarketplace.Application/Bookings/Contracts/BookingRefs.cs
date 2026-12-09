using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Bookings.Contracts;

// Small shapes shared by the booking lists and details.

/// <summary>The service, named in the request language (English when there is no Nepali name).</summary>
public sealed record ServiceRef(Guid PublicId, string Name);

/// <summary>Who does the job, as the customer sees them: never a phone number or a full legal name.</summary>
public sealed record ProviderRef(Guid PublicId, string DisplayName, ProviderType Type, string? PhotoUrl);

/// <summary>The company team member doing the job (first name only).</summary>
public sealed record MemberRef(Guid PublicId, string? FirstName);

public sealed record BookingPhoto(Guid FileId, BookingFileKind Kind);

/// <summary>Set once the booking is cancelled. The fee is null when none applies.</summary>
public sealed record CancellationInfo(string ByRole, string? ReasonLabel, DateTime CancelledAtUtc, decimal? Fee);

/// <summary>A page of a long list; <c>nextCursor</c> is null on the last page.</summary>
public sealed record BookingPage<T>(IReadOnlyList<T> Items, string? NextCursor);
