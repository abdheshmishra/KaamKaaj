using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Foundation;

/// <summary>Problem Details rules used by both the exception handler and MVC.</summary>
internal static class ProblemDetailsDefaults
{
    public const string TypeBaseUri = "https://errors.workermarketplace.example/";

    public static void Apply(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var status = problem.Status ?? context.HttpContext.Response.StatusCode;

        if (!problem.Extensions.TryGetValue("code", out var code) || code is not string)
        {
            code = CodeForStatus(status);
            problem.Extensions["code"] = code;
        }

        problem.Type = TypeBaseUri + code;
        problem.Extensions["traceId"] = CorrelationIdMiddleware.GetTraceId(context.HttpContext);
        problem.Extensions.Remove("requestId"); // keep one reference value only
    }

    /// <summary>Malformed JSON, wrong types or unknown properties: 400 BAD_REQUEST.</summary>
    public static IActionResult InvalidModelState(ActionContext context)
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "The request could not be read.",
        };
        problem.Extensions["code"] = ErrorCodes.BadRequest;
        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" },
        };
    }

    public static string CodeForStatus(int status) => status switch
    {
        StatusCodes.Status400BadRequest => ErrorCodes.BadRequest,
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthenticated,
        StatusCodes.Status403Forbidden => ErrorCodes.Forbidden,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status405MethodNotAllowed => ErrorCodes.MethodNotAllowed,
        StatusCodes.Status409Conflict => ErrorCodes.ConcurrencyConflict,
        StatusCodes.Status412PreconditionFailed => ErrorCodes.PreconditionFailed,
        StatusCodes.Status413PayloadTooLarge => ErrorCodes.FileTooLarge,
        StatusCodes.Status415UnsupportedMediaType => ErrorCodes.UnsupportedFileType,
        StatusCodes.Status422UnprocessableEntity => ErrorCodes.ValidationFailed,
        StatusCodes.Status428PreconditionRequired => ErrorCodes.PreconditionRequired,
        StatusCodes.Status429TooManyRequests => ErrorCodes.RateLimited,
        StatusCodes.Status503ServiceUnavailable => ErrorCodes.ServiceUnavailable,
        _ => ErrorCodes.InternalError,
    };
}
