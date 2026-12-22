using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>This phone's push address: the apps register it after the person allows notifications.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/me/device-tokens")]
[Produces("application/json")]
[Authorize]
public sealed class MyDevicesController(DeviceTokenService devices, ICurrentUser currentUser) : ControllerBase
{
    [HttpPut]
    public async Task<ActionResult<DeviceTokenRegistered>> Register(DeviceTokenRequest request,
        [FromServices] IValidator<DeviceTokenRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var sessionId = Guid.TryParse(User.FindFirst(AuthClaims.Session)?.Value, out var id)
            ? id
            : throw IdentityErrors.SignInRequired();
        var userId = currentUser.UserId ?? throw IdentityErrors.SignInRequired();
        return Ok(await devices.RegisterAsync(userId, sessionId, request, ct).ConfigureAwait(false));
    }

    [HttpPost("disable")]
    [RequireIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Disable(DisableDeviceTokenRequest request,
        [FromServices] IValidator<DisableDeviceTokenRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var userId = currentUser.UserId ?? throw IdentityErrors.SignInRequired();
        await devices.DisableAsync(userId, request, ct).ConfigureAwait(false);
        return NoContent();
    }
}
