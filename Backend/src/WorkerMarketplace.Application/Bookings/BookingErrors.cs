using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>Booking error codes and their user-facing messages.</summary>
public static class BookingErrors
{
    public const string ProfileIncomplete = "PROFILE_INCOMPLETE";
    public const string ServiceNotBookable = "SERVICE_NOT_BOOKABLE";
    public const string AreaNotServed = "AREA_NOT_SERVED";
    public const string ProviderUnavailable = "PROVIDER_UNAVAILABLE";
    public const string SlotTaken = "SLOT_TAKEN";
    public const string CompanyNoAvailableMember = "COMPANY_NO_AVAILABLE_MEMBER";
    public const string PriceChanged = "PRICE_CHANGED";
    public const string AlreadyAccepted = "ALREADY_ACCEPTED";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string ResponseWindowExpired = "RESPONSE_WINDOW_EXPIRED";

    public static AppException ProfileNotFinished() =>
        new(ErrorKind.Forbidden, ProfileIncomplete, "Please add your name and accept the terms before booking.");

    public static AppException NotBookable(string message = "This service can't be booked right now.") =>
        new(ErrorKind.Conflict, ServiceNotBookable, message);

    public static AppException AreaNotServedNow() =>
        new(ErrorKind.BusinessRule, AreaNotServed, "We don't serve this address's area yet.");

    public static AppException Unavailable() =>
        new(ErrorKind.Conflict, ProviderUnavailable, "This provider can't take this job at that time.");

    public static AppException Taken() =>
        new(ErrorKind.Conflict, SlotTaken, "That time has just been taken. Please choose another time.");

    public static AppException NoFreeMember() =>
        new(ErrorKind.Conflict, CompanyNoAvailableMember, "The company has no team member free at that time.");

    public static AppException ResponseTooLate() =>
        new(ErrorKind.Conflict, ResponseWindowExpired, "The time to answer this request has passed.");

    /// <summary>
    /// The booking is no longer where the caller thought it was. The body says where it is now and what the caller
    /// can do, so the app can refresh.
    /// </summary>
    public static AppException WrongState(BookingStatus currentStatus, IReadOnlyList<string> allowedActions)
    {
        var code = currentStatus is BookingStatus.Requested or BookingStatus.Cancelled
            ? InvalidStateTransition
            : AlreadyAccepted;
        var message = code == AlreadyAccepted
            ? "This request has already been accepted."
            : "This booking has changed. Please refresh.";
        return new AppException(ErrorKind.Conflict, code, message)
            .WithDetail("currentStatus", currentStatus.ToString())
            .WithDetail("allowedActions", allowedActions);
    }
}
