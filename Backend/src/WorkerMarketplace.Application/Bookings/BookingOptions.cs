namespace WorkerMarketplace.Application.Bookings;

/// <summary>Booking settings, read from the "Bookings" configuration section until system settings exist.</summary>
public sealed class BookingOptions
{
    public const string Section = "Bookings";

    /// <summary>Company bookings: a member should be assigned this many minutes before the start time.</summary>
    public int AssignBeforeSlotMinutes { get; set; } = 120;

    /// <summary>How often the booking timers (unanswered requests) run.</summary>
    public int TimerIntervalSeconds { get; set; } = 60;

    /// <summary>Switched off in tests, which run the timers by hand.</summary>
    public bool TimersEnabled { get; set; } = true;
}
