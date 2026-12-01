using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Tests.Unit;

/// <summary>Every error kind and HTTP status maps to the agreed status and default error code.</summary>
public sealed class ErrorMappingTests
{
    [Theory]
    [InlineData(ErrorKind.BadRequest, 400)]
    [InlineData(ErrorKind.Unauthenticated, 401)]
    [InlineData(ErrorKind.Forbidden, 403)]
    [InlineData(ErrorKind.NotFound, 404)]
    [InlineData(ErrorKind.Conflict, 409)]
    [InlineData(ErrorKind.PreconditionFailed, 412)]
    [InlineData(ErrorKind.PayloadTooLarge, 413)]
    [InlineData(ErrorKind.UnsupportedMediaType, 415)]
    [InlineData(ErrorKind.BusinessRule, 422)]
    [InlineData(ErrorKind.PreconditionRequired, 428)]
    [InlineData(ErrorKind.RateLimited, 429)]
    [InlineData(ErrorKind.ServiceUnavailable, 503)]
    public void Error_kind_maps_to_contract_status(ErrorKind kind, int expectedStatus) =>
        Assert.Equal(expectedStatus, ApiExceptionHandler.StatusFor(kind));

    [Fact]
    public void Every_error_kind_has_a_mapping() =>
        Assert.All(Enum.GetValues<ErrorKind>(), kind => Assert.NotEqual(500, ApiExceptionHandler.StatusFor(kind)));

    [Theory]
    [InlineData(400, "BAD_REQUEST")]
    [InlineData(401, "UNAUTHENTICATED")]
    [InlineData(403, "FORBIDDEN")]
    [InlineData(404, "NOT_FOUND")]
    [InlineData(422, "VALIDATION_FAILED")]
    [InlineData(429, "RATE_LIMITED")]
    [InlineData(500, "INTERNAL_ERROR")]
    [InlineData(503, "SERVICE_UNAVAILABLE")]
    public void Status_without_a_code_gets_the_default_code(int status, string expectedCode) =>
        Assert.Equal(expectedCode, ProblemDetailsDefaults.CodeForStatus(status));

    [Fact]
    public void Not_found_helper_uses_the_not_found_code()
    {
        var error = AppException.NotFound();

        Assert.Equal(ErrorKind.NotFound, error.Kind);
        Assert.Equal(ErrorCodes.NotFound, error.Code);
    }
}
