namespace WorkerMarketplace.Core.Bookings;

/// <summary>What a customer's booking code proves: the worker arrived, or the work is done.</summary>
public enum BookingCodePurpose
{
    Arrival,
    Completion,
}
