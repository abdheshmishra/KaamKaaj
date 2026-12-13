using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>Works out <c>allowedActions</c> for the caller.</summary>
internal static class AllowedActions
{
    /// <param name="booking">The booking as it is now.</param>
    /// <param name="caller">Which side the caller is on.</param>
    /// <param name="nowUtc">The current time (timers decide some buttons).</param>
    /// <param name="hasMember">Whether a company member is currently assigned to the job.</param>
    /// <param name="assignedToCaller">
    /// Whether the caller is the company member (or admin) currently assigned to the job. Individual workers always
    /// do their own jobs.
    /// </param>
    public static IReadOnlyList<string> For(Booking booking, BookingCaller caller, DateTime nowUtc,
        bool hasMember = false, bool assignedToCaller = false)
    {
        if (caller == BookingCaller.Customer)
        {
            return ForCustomer(booking, nowUtc);
        }

        var actions = new List<string>();
        var canAnswer = caller is BookingCaller.IndividualWorker or BookingCaller.CompanyAdmin;
        var stillOpen = booking.Status == BookingStatus.Requested
                        && (booking.ResponseDueAt is null || nowUtc <= booking.ResponseDueAt);
        if (canAnswer && stillOpen)
        {
            actions.Add(BookingActions.Accept);
            actions.Add(BookingActions.Reject);
        }

        // A company admin picks a member until the start time, and can move the job until the member sets off.
        if (caller == BookingCaller.CompanyAdmin)
        {
            if (NeedsMember(booking) && !hasMember && nowUtc < booking.SlotStart)
            {
                actions.Add(BookingActions.Assign);
            }

            if (booking.Status is BookingStatus.Accepted or BookingStatus.QuotationApproved
                && hasMember && booking.EnRouteAt is null)
            {
                actions.Add(BookingActions.Reassign);
            }
        }

        if (caller == BookingCaller.IndividualWorker || assignedToCaller)
        {
            actions.AddRange(WorkSteps(booking));
        }

        // Prices on the booking come from the worker or company admin; a company member flags extra work instead.
        if (canAnswer && booking.Status is BookingStatus.Inspection or BookingStatus.InProgress)
        {
            actions.Add(BookingActions.SubmitQuote);
        }

        if (caller == BookingCaller.CompanyMember && assignedToCaller && booking.Status == BookingStatus.InProgress)
        {
            actions.Add(BookingActions.FlagExtraWork);
        }

        if (canAnswer && BookingStatuses.Cancellable.Contains(booking.Status))
        {
            actions.Add(BookingActions.Cancel);
        }

        if (CanReportProblem(booking, caller, nowUtc))
        {
            actions.Add(BookingActions.ReportProblem);
        }

        return actions;
    }

    /// <summary>
    /// A company job waiting for a team member: a fixed-price job in Assigned, or an accepted inspection or quoted
    /// job before anyone has set off (the caller checks there is no member yet).
    /// </summary>
    public static bool NeedsMember(Booking booking) =>
        booking.Status == BookingStatus.Assigned
        || (booking.BookingType != BookingType.FixedPrice
            && booking.Status is BookingStatus.Accepted or BookingStatus.QuotationApproved
            && booking.EnRouteAt is null);

    /// <summary>
    /// The customer can report a problem instead of confirming handed-in work. After completion either side (not a
    /// company member) can, for a few days.
    /// </summary>
    public static bool CanReportProblem(Booking booking, BookingCaller caller, DateTime nowUtc) =>
        caller != BookingCaller.CompanyMember
        && ((booking.Status == BookingStatus.WorkSubmitted && caller == BookingCaller.Customer)
            || (booking.Status == BookingStatus.Completed && booking.CompletedAt is not null
                && nowUtc <= booking.CompletedAt.Value.AddDays(BookingProblemService.DisputeWindowDays)));

    /// <summary>The history role written for a caller.</summary>
    public static string ActorRoleOf(BookingCaller caller) => caller switch
    {
        BookingCaller.Customer => ActorRoles.Customer,
        BookingCaller.IndividualWorker => ActorRoles.Provider,
        BookingCaller.CompanyAdmin => ActorRoles.CompanyAdmin,
        _ => ActorRoles.Member,
    };

    /// <summary>The next step for the person doing the job.</summary>
    private static IEnumerable<string> WorkSteps(Booking booking) => booking.Status switch
    {
        BookingStatus.Accepted or BookingStatus.QuotationApproved when booking.EnRouteAt is null =>
            [BookingActions.StartTravel],
        BookingStatus.WorkerEnRoute => [BookingActions.VerifyArrival],
        BookingStatus.QuotationApproved when booking.ArrivedAt is not null => [BookingActions.StartWork],
        BookingStatus.Arrived when booking.BookingType == BookingType.Inspection => [BookingActions.StartInspection],
        BookingStatus.Arrived when booking.BookingType == BookingType.FixedPrice
                                   || booking.ApprovedQuoteVersionId is not null => [BookingActions.StartWork],
        BookingStatus.InProgress => [BookingActions.SubmitWork],
        BookingStatus.WorkSubmitted => [BookingActions.VerifyCompletion],
        _ => [],
    };

    /// <summary>
    /// The customer shows codes while the worker is on the way and after the work is submitted, and can cancel until
    /// the work starts. They can report a problem with handed-in or completed work.
    /// </summary>
    private static List<string> ForCustomer(Booking booking, DateTime nowUtc)
    {
        IEnumerable<string> codes = booking.Status switch
        {
            BookingStatus.WorkerEnRoute => [BookingActions.ShowArrivalCode],
            BookingStatus.WorkSubmitted => [BookingActions.ShowCompletionCode, BookingActions.ConfirmCompletion],
            _ => [],
        };
        var actions = codes.ToList();
        if (BookingStatuses.Cancellable.Contains(booking.Status))
        {
            actions.Add(BookingActions.Cancel);
        }

        if (CanReportProblem(booking, BookingCaller.Customer, nowUtc))
        {
            actions.Add(BookingActions.ReportProblem);
        }

        return actions;
    }
}
