using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Tests.Api;

/// <summary>Endpoints that exist only inside the tests, to drive the shared error handling.</summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[Route(ApiRoutes.Prefix + "/test-only")]
public sealed class TestOnlyController : ControllerBase
{
    public const string SecretInException = "Server=secret-host;Password=do-not-leak";

    [HttpGet("crash")]
    public IActionResult Crash() => throw new InvalidOperationException(SecretInException);

    [HttpGet("slot-taken")]
    public IActionResult SlotTaken() =>
        throw new AppException(ErrorKind.Conflict, "SLOT_TAKEN", "This time slot is no longer available.");

    [HttpGet("not-yours")]
    public IActionResult NotYours() => throw AppException.NotFound();

    /// <summary>The caller's address and scheme as the API sees them (proxy header tests).</summary>
    [HttpGet("caller")]
    public IActionResult Caller() =>
        Ok(new { ip = HttpContext.Connection.RemoteIpAddress?.ToString(), scheme = HttpContext.Request.Scheme });

    [HttpPost("echo")]
    public IActionResult Echo(EchoRequest request) => Ok(request);
}
