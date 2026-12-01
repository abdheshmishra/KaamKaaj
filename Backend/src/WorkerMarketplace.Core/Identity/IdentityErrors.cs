using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>Sign-in error codes and their user-facing messages (API_AUTH_CATALOG_PROVIDERS §1).</summary>
public static class IdentityErrors
{
    public const string OtpInvalid = "OTP_INVALID";
    public const string OtpExpired = "OTP_EXPIRED";
    public const string OtpAttemptsExceeded = "OTP_ATTEMPTS_EXCEEDED";
    public const string AccountDeactivated = "ACCOUNT_DEACTIVATED";

    public static AppException WrongCode(int attemptsRemaining) =>
        new AppException(ErrorKind.BusinessRule, OtpInvalid, "That code is not correct.")
            .WithDetail("attemptsRemaining", attemptsRemaining);

    public static AppException NoMatchingCode() =>
        new(ErrorKind.BusinessRule, OtpInvalid, "That code is not correct.");

    public static AppException CodeExpired() =>
        new(ErrorKind.BusinessRule, OtpExpired, "This code has expired. Please ask for a new one.");

    public static AppException TooManyAttempts() =>
        new(ErrorKind.BusinessRule, OtpAttemptsExceeded, "Too many wrong attempts. Please ask for a new code.");

    public static AppException Deactivated() =>
        new(ErrorKind.Forbidden, AccountDeactivated, "This account is closed.");

    public static AppException SignInRequired() =>
        new(ErrorKind.Unauthenticated, ErrorCodes.Unauthenticated, "Please sign in again.");

    public static AppException TooManyRequests(TimeSpan retryAfter) =>
        new(ErrorKind.RateLimited, ErrorCodes.RateLimited, "Too many requests. Please wait and try again.")
        {
            RetryAfter = retryAfter < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : retryAfter,
        };

    public static AppException SmsUnavailable() =>
        new(ErrorKind.ServiceUnavailable, ErrorCodes.ServiceUnavailable,
            "We couldn't send the code right now. Please try again in a few minutes.");
}
