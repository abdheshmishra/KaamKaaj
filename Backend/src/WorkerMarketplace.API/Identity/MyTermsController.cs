using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Identity.Contracts;

namespace WorkerMarketplace.API.Identity;

/// <summary>
/// Accepting the Terms and Privacy policy and confirming the age (finishes a new account that has a name).
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/me/terms-acceptances")]
[Produces("application/json")]
[Authorize]
public sealed class MyTermsController(TermsAcceptanceService terms) : ControllerBase
{
    [HttpPost]
    [RequireIdempotencyKey]
    public async Task<ActionResult<TermsAccepted>> Accept(TermsAcceptanceRequest request,
        [FromServices] IValidator<TermsAcceptanceRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var accepted = await terms.AcceptAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, accepted);
    }
}
