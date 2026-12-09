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
    public const string Assign = "assign";
    public const string Reassign = "reassign";
    public const string StartTravel = "start-travel";
    public const string VerifyArrival = "verify-arrival";
    public const string StartWork = "start-work";
    public const string SubmitWork = "submit-work";
    public const string VerifyCompletion = "verify-completion";
    public const string ConfirmCompletion = "confirm-completion";
    public const string ShowArrivalCode = "show-arrival-code";
    public const string ShowCompletionCode = "show-completion-code";

    /// <summary>History only: a company job still had no member when its start time came.</summary>
    public const string CancelUnassigned = "cancel-unassigned";

    /// <summary>History only: the provider did not answer in time.</summary>
    public const string Expire = "expire";
}
