namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// The action names apps receive in <c>allowedActions</c> and that the status history records. Only actions whose
/// endpoints exist are ever offered.
/// </summary>
public static class BookingActions
{
    public const string Create = "create";
    public const string Accept = "accept";
    public const string Reject = "reject";

    /// <summary>History only: the provider did not answer in time.</summary>
    public const string Expire = "expire";
}
