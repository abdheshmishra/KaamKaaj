namespace WorkerMarketplace.Core.Common;

/// <summary>
/// The kind of problem a business error represents. The API turns each kind into an HTTP status;
/// Core itself knows nothing about HTTP.
/// </summary>
public enum ErrorKind
{
    BadRequest,
    Unauthenticated,
    Forbidden,
    NotFound,
    Conflict,
    PreconditionFailed,
    PayloadTooLarge,
    UnsupportedMediaType,
    BusinessRule,
    PreconditionRequired,
    RateLimited,
    ServiceUnavailable,
}
