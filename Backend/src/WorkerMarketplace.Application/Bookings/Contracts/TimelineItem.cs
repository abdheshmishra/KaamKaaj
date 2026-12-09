using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>One status change, oldest first. No staff names and no free-text notes.</summary>
public sealed record TimelineItem(
    DateTime OccurredAtUtc,
    BookingStatus? FromStatus,
    BookingStatus ToStatus,
    string Action,
    string ActorRole,
    string? ReasonLabel);
