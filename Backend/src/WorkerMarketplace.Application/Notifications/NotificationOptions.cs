namespace WorkerMarketplace.Application.Notifications;

/// <summary>"Notifications" settings: the outbox worker (D-096).</summary>
public sealed class NotificationOptions
{
    public const string Section = "Notifications";

    /// <summary>Off in tests, which run the worker's rounds themselves.</summary>
    public bool WorkerEnabled { get; set; } = true;

    /// <summary>Seconds between rounds of the outbox worker.</summary>
    public int WorkerIntervalSeconds { get; set; } = 5;

    /// <summary>Events handled per round.</summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>Tries before an event is given up (status Dead) and logged.</summary>
    public int MaxAttempts { get; set; } = 8;

    /// <summary>Seconds an event stays claimed; one left in "Processing" longer (a crash) is tried again.</summary>
    public int ClaimSeconds { get; set; } = 120;

    /// <summary>Also send the critical notifications (<see cref="NotificationCatalog.SmsTypes"/>) by SMS (D-101).</summary>
    public bool CriticalSms { get; set; } = true;

    /// <summary>
    /// Tell the customer, the provider side and the admins on WhatsApp when a booking is made, accepted and finished
    /// (D-131). Only when WhatsApp is set up.
    /// </summary>
    public bool WhatsAppUpdates { get; set; } = true;
}
