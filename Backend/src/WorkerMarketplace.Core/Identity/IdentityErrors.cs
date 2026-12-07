using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>Sign-in error codes and their user-facing messages.</summary>
public static class IdentityErrors
{
    public const string OtpInvalid = "OTP_INVALID";
    public const string OtpExpired = "OTP_EXPIRED";
    public const string OtpAttemptsExceeded = "OTP_ATTEMPTS_EXCEEDED";
    public const string AccountDeactivated = "ACCOUNT_DEACTIVATED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string TermsVersionOutdated = "TERMS_VERSION_OUTDATED";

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

    /// <summary>The user read an older version of a document; the app reloads the text.</summary>
    public static AppException TermsOutdated() =>
        new(ErrorKind.Conflict, TermsVersionOutdated, "These terms have been updated. Please read the new version.");

    public static AppException SignInRequired() =>
        new(ErrorKind.Unauthenticated, ErrorCodes.Unauthenticated, "Please sign in again.");

    public static AppException TooManyRequests(TimeSpan retryAfter) =>
        new(ErrorKind.RateLimited, ErrorCodes.RateLimited, "Too many requests. Please wait and try again.")
        {
            RetryAfter = retryAfter < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : retryAfter,
        };

    /// <summary>One answer for every staff step-1 failure, so nobody can learn which emails exist.</summary>
    public static AppException WrongEmailOrPassword() =>
        new(ErrorKind.BusinessRule, InvalidCredentials, "Email or password is incorrect.");

    public static AppException AccountLocked(TimeSpan retryAfter) =>
        new(ErrorKind.RateLimited, ErrorCodes.RateLimited, "Too many wrong passwords. Please try again later.")
        {
            RetryAfter = retryAfter < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : retryAfter,
        };

    public static AppException LinkInvalid() =>
        new(ErrorKind.NotFound, ErrorCodes.NotFound,
            "This link is invalid or has expired. Ask an administrator to send a new one.");

    public static AppException ChallengeInvalid() =>
        new(ErrorKind.NotFound, ErrorCodes.NotFound,
            "Your sign-in step has expired. Please enter your email and password again.");

    public static AppException SmsUnavailable() =>
        new(ErrorKind.ServiceUnavailable, ErrorCodes.ServiceUnavailable,
            "We couldn't send the code right now. Please try again in a few minutes.");
}
