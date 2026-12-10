using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>Error codes and messages for requests for quotes, quotes and inspection offers.</summary>
public static class QuoteErrors
{
    public const string AlreadyResponded = "ALREADY_RESPONDED";
    public const string JobRequestClosed = "JOB_REQUEST_CLOSED";
    public const string ValidityOutOfRange = "VALIDITY_OUT_OF_RANGE";
    public const string QuoteExpired = "QUOTE_EXPIRED";
    public const string QuoteSuperseded = "QUOTE_SUPERSEDED";
    public const string QuoteNotAvailable = "QUOTE_NOT_AVAILABLE";
    public const string OfferNotAvailable = "OFFER_NOT_AVAILABLE";
    public const string InspectionNotOffered = "INSPECTION_NOT_OFFERED";
    public const string QuoteExists = "QUOTE_EXISTS";
    public const string ExtraWorkPending = "EXTRA_WORK_QUOTE_PENDING";
    public const string QuoteBelowStartingPrice = "QUOTE_BELOW_STARTING_PRICE";

    public static AppException AnsweredAlready() =>
        new(ErrorKind.Conflict, AlreadyResponded, "You have already answered this request.");

    public static AppException Closed(JobRequestStatus status) =>
        new AppException(ErrorKind.Conflict, JobRequestClosed, "This request is no longer open.")
            .WithDetail("currentStatus", status.ToString());

    public static AppException ValidityNotAllowed(int maxDays) =>
        new AppException(ErrorKind.BusinessRule, ValidityOutOfRange,
                $"A price can be valid from now up to {maxDays} days.")
            .WithDetail("maxDays", maxDays);

    public static AppException Expired() =>
        new(ErrorKind.Conflict, QuoteExpired, "This price is no longer valid. Ask the provider for a new one.");

    public static AppException Superseded(int latestVersionNo) =>
        new AppException(ErrorKind.Conflict, QuoteSuperseded, "The provider has sent a newer price.")
            .WithDetail("latestVersionNo", latestVersionNo);

    public static AppException QuoteGone() =>
        new(ErrorKind.Conflict, QuoteNotAvailable, "This price can't be chosen any more.");

    public static AppException OfferGone() =>
        new(ErrorKind.Conflict, OfferNotAvailable, "This inspection offer is no longer available.");

    public static AppException NoInspectionFee() =>
        new(ErrorKind.Conflict, InspectionNotOffered, "This service has no inspection visit.");

    public static AppException ThreadExists() =>
        new(ErrorKind.Conflict, QuoteExists, "This booking already has this price. Send a new version instead.");

    public static AppException BelowStartingPrice(decimal startingPrice) =>
        new AppException(ErrorKind.BusinessRule, QuoteBelowStartingPrice,
                "The price can't be lower than the starting price the customer was shown.")
            .WithDetail("startingPrice", startingPrice);
}
