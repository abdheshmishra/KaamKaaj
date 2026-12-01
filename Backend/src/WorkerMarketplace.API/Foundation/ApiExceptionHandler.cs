using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Turns exceptions into Problem Details. Known <see cref="AppException"/>s keep their code and user-safe message;
/// anything else becomes a generic 500 INTERNAL_ERROR - no stack traces, SQL or secrets leave the API.
/// </summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails problem;

        switch (exception)
        {
            case AppException app:
                problem = app.Errors is { Count: > 0 }
                    ? new ValidationProblemDetails(app.Errors.ToDictionary(e => e.Key, e => e.Value))
                    : new ProblemDetails();
                problem.Status = StatusFor(app.Kind);
                problem.Title = app.Message;
                problem.Extensions["code"] = app.Code;
                foreach (var (name, value) in app.Details)
                {
                    problem.Extensions[name] = value;
                }

                if (app.RetryAfter is { } wait)
                {
                    var seconds = (int)Math.Ceiling(wait.TotalSeconds);
                    httpContext.Response.Headers.RetryAfter =
                        seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                logger.LogInformation("Request ended with {ErrorCode} ({Status})", app.Code, problem.Status);
                break;

            case BadHttpRequestException bad:
                problem = new ProblemDetails
                {
                    Status = bad.StatusCode,
                    Title = "The request could not be read.",
                };
                logger.LogInformation("Bad request ({Status})", bad.StatusCode);
                break;

            case OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested:
                // The caller went away; nothing useful to send.
                return true;

            default:
                logger.LogError(exception, "Unhandled exception");
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Something went wrong on our side. Please try again.",
                };
                problem.Extensions["code"] = ErrorCodes.InternalError;
                break;
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        }).ConfigureAwait(false);
    }

    internal static int StatusFor(ErrorKind kind) => kind switch
    {
        ErrorKind.BadRequest => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorKind.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
        ErrorKind.UnsupportedMediaType => StatusCodes.Status415UnsupportedMediaType,
        ErrorKind.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        ErrorKind.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
        ErrorKind.RateLimited => StatusCodes.Status429TooManyRequests,
        ErrorKind.ServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
