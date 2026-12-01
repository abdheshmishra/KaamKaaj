namespace WorkerMarketplace.Core.Common;

/// <summary>
/// Stable error codes that apps branch on (API_CONTRACT §4). Module-specific codes are added next to
/// their modules as they are built.
/// </summary>
public static class ErrorCodes
{
    public const string BadRequest = "BAD_REQUEST";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string TokenExpired = "TOKEN_EXPIRED";
    public const string Forbidden = "FORBIDDEN";
    public const string AccountSuspended = "ACCOUNT_SUSPENDED";
    public const string AccountRestricted = "ACCOUNT_RESTRICTED";
    public const string ProviderNotApproved = "PROVIDER_NOT_APPROVED";
    public const string IdempotencyKeyRequired = "IDEMPOTENCY_KEY_REQUIRED";
    public const string NotFound = "NOT_FOUND";
    public const string MethodNotAllowed = "METHOD_NOT_ALLOWED";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string PreconditionFailed = "PRECONDITION_FAILED";
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string UnsupportedFileType = "UNSUPPORTED_FILE_TYPE";
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string PreconditionRequired = "PRECONDITION_REQUIRED";
    public const string RateLimited = "RATE_LIMITED";
    public const string DuplicateName = "DUPLICATE_NAME";
    public const string AlreadyInState = "ALREADY_IN_STATE";
    public const string ActivationBlocked = "ACTIVATION_BLOCKED";
    public const string InternalError = "INTERNAL_ERROR";
    public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
}
