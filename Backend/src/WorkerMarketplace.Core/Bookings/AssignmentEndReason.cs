namespace WorkerMarketplace.Core.Bookings;

/// <summary>Why an assignment stopped being the current one.</summary>
public enum AssignmentEndReason
{
    Reassigned,
    Cancelled,
    Completed,
}
