namespace WorkerMarketplace.Application.Abstractions;

/// <summary>Database features that bookings need and plain EF Core does not offer.</summary>
public interface IBookingCalendar
{
    /// <summary>
    /// Locks one provider's calendar until the current transaction ends. Booking requests and acceptances for the
    /// same provider then take turns, so two of them can never both see a free slot and both take it.
    /// Needs an open transaction.
    /// </summary>
    Task LockProviderAsync(long providerId, CancellationToken ct);

    /// <summary>The next booking number, e.g. <c>WM-10001</c>. Never repeats, even across failed requests.</summary>
    Task<string> NextBookingNumberAsync(CancellationToken ct);
}
