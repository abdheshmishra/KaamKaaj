using Microsoft.AspNetCore.Mvc.Filters;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Endpoint marked "Idempotency: required" (API_CONTRACT §7): the <c>Idempotency-Key: &lt;uuid&gt;</c> header must be
/// present (428 IDEMPOTENCY_KEY_REQUIRED) and be a UUID (400). Storing keys and replaying the first response
/// (ops.IdempotencyRecords) is added with the first endpoints that create records (D-043); endpoints using this so far
/// are naturally repeat-safe.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireIdempotencyKeyAttribute : Attribute, IAsyncActionFilter
{
    public const string HeaderName = "Idempotency-Key";

    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var value = context.HttpContext.Request.Headers[HeaderName].ToString();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new AppException(ErrorKind.PreconditionRequired, ErrorCodes.IdempotencyKeyRequired,
                "This request needs an Idempotency-Key header.");
        }

        if (!Guid.TryParse(value, out _))
        {
            throw new AppException(ErrorKind.BadRequest, ErrorCodes.BadRequest, "The Idempotency-Key header must be a UUID.");
        }

        return next();
    }
}
