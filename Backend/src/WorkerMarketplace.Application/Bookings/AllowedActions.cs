using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>Works out <c>allowedActions</c> for the caller.</summary>
internal static class AllowedActions
{
    public static IReadOnlyList<string> For(Booking booking, BookingCaller caller, DateTime nowUtc)
    {
        var canAnswer = caller is BookingCaller.IndividualWorker or BookingCaller.CompanyAdmin;
        var stillOpen = booking.Status == BookingStatus.Requested
                        && (booking.ResponseDueAt is null || nowUtc <= booking.ResponseDueAt);
        return canAnswer && stillOpen ? [BookingActions.Accept, BookingActions.Reject] : [];
    }

    /// <summary>The history role written for a caller.</summary>
    public static string ActorRoleOf(BookingCaller caller) => caller switch
    {
        BookingCaller.Customer => ActorRoles.Customer,
        BookingCaller.IndividualWorker => ActorRoles.Provider,
        BookingCaller.CompanyAdmin => ActorRoles.CompanyAdmin,
        _ => ActorRoles.Member,
    };
}
