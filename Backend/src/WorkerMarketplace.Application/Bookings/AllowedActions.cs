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
            return ForCustomer(booking);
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
            if (booking.Status == BookingStatus.Assigned && !hasMember && nowUtc < booking.SlotStart)
            {
                actions.Add(BookingActions.Assign);
            }

            if (booking.Status == BookingStatus.Accepted && hasMember && booking.EnRouteAt is null)
            {
                actions.Add(BookingActions.Reassign);
            }
        }

        if (caller == BookingCaller.IndividualWorker || assignedToCaller)
        {
            actions.AddRange(WorkSteps(booking));
        }

        return actions;
    }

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
        BookingStatus.Accepted when booking.EnRouteAt is null => [BookingActions.StartTravel],
        BookingStatus.WorkerEnRoute => [BookingActions.VerifyArrival],
        BookingStatus.Arrived when booking.BookingType == BookingType.FixedPrice => [BookingActions.StartWork],
        BookingStatus.InProgress => [BookingActions.SubmitWork],
        BookingStatus.WorkSubmitted => [BookingActions.VerifyCompletion],
        _ => [],
    };

    /// <summary>The customer shows codes while the worker is on the way and after the work is submitted.</summary>
    private static IReadOnlyList<string> ForCustomer(Booking booking) => booking.Status switch
    {
        BookingStatus.WorkerEnRoute => [BookingActions.ShowArrivalCode],
        BookingStatus.WorkSubmitted => [BookingActions.ShowCompletionCode, BookingActions.ConfirmCompletion],
        _ => [],
    };
}
