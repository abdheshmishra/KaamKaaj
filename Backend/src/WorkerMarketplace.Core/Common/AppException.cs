namespace WorkerMarketplace.Core.Common;

/// <summary>
/// A known, expected problem (a broken business rule, a missing record, a conflict). The API returns it
/// to the caller as an RFC 7807 problem with <see cref="Code"/>; the message must be safe to show users.
/// Unexpected failures are ordinary exceptions and become a generic 500 INTERNAL_ERROR.
/// </summary>
public class AppException : Exception
{
    public AppException(ErrorKind kind, string code, string message,
        IReadOnlyDictionary<string, string[]>? errors = null)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Kind = kind;
        Code = code;
        Errors = errors;
    }

    public AppException() : this(ErrorKind.BusinessRule, ErrorCodes.InternalError, "Something went wrong.") { }

    public AppException(string message) : this(ErrorKind.BusinessRule, ErrorCodes.InternalError, message) { }

    public AppException(string message, Exception innerException) : base(message, innerException)
    {
        Kind = ErrorKind.BusinessRule;
        Code = ErrorCodes.InternalError;
    }

    public ErrorKind Kind { get; }

    /// <summary>Stable machine-readable code, e.g. <c>SLOT_TAKEN</c>.</summary>
    public string Code { get; }

    /// <summary>Field-level problems (field name to codes), only for validation errors.</summary>
    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    /// <summary>Extra safe-to-show values added to the error body, e.g. <c>attemptsRemaining</c>.</summary>
    public Dictionary<string, object?> Details { get; } = [];

    /// <summary>For 429 responses: how long the caller should wait (sent as the Retry-After header).</summary>
    public TimeSpan? RetryAfter { get; init; }

    public AppException WithDetail(string name, object? value)
    {
        Details[name] = value;
        return this;
    }

    /// <summary>Not found, or not yours: both look the same to the caller (API_CONTRACT §3).</summary>
    public static AppException NotFound() =>
        new(ErrorKind.NotFound, ErrorCodes.NotFound, "We couldn't find that.");
}
