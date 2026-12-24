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
    public const string StartInspection = "start-inspection";
    public const string SubmitQuote = "submit-quote";
    public const string ReviseQuote = "revise-quote";
    public const string ApproveQuote = "approve-quote";
    public const string RejectQuote = "reject-quote";
    public const string WithdrawQuote = "withdraw-quote";
    public const string NoNewPrice = "no-new-price";
    public const string FlagExtraWork = "flag-extra-work";
    public const string ShowArrivalCode = "show-arrival-code";
    public const string ShowCompletionCode = "show-completion-code";
    public const string ReportProblem = "report-problem";
    public const string Review = "review";

    /// <summary>History only: a company job still had no member when its start time came.</summary>
    public const string CancelUnassigned = "cancel-unassigned";

    /// <summary>History only: the provider did not answer in time.</summary>
    public const string Expire = "expire";
    public const string Cancel = "cancel";

    /// <summary>An admin completed the job without the customer's confirmation (D-015).</summary>
    public const string CompleteManual = "complete-manual";
    public const string ResolveDispute = "resolve-dispute";
}
