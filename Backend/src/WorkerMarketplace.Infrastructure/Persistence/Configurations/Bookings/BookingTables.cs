namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

/// <summary>Shared settings for the booking tables (schema "bkg").</summary>
internal static class BookingTables
{
    public const string Schema = "bkg";

    /// <summary>
    /// Numbers for <c>WM-10001</c>, <c>WM-10002</c>, ... — a database sequence, so two bookings never share one.
    /// </summary>
    public const string NumberSequence = "BookingNumberSeq";
    public const long FirstNumber = 10001;
}
