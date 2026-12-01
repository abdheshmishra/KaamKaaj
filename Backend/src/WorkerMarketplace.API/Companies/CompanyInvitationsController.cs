using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Companies.Contracts;

namespace WorkerMarketplace.API.Companies;

/// <summary>
/// Company invitations: the admin invites and cancels; the invited person opens the link and joins.
/// The link's token is part of the path and is hidden in the request logs.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/company/invitations")]
[Produces("application/json")]
public sealed class CompanyInvitationsController(
    CompanyInvitationService invitations,
    InvitationAcceptanceService acceptance) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = AccessPolicies.CompanyAdmin)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<InvitationItem>> Invite(InviteRequest request,
        [FromServices] IValidator<InviteRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var invitation = await invitations.InviteAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, invitation);
    }

    [HttpPost("{invitationId:guid}/revoke")]
    [Authorize(Policy = AccessPolicies.CompanyAdmin)]
    [RequireIdempotencyKey]
    public async Task<IActionResult> Revoke(Guid invitationId, CancellationToken ct)
    {
        await invitations.RevokeAsync(invitationId, ct).ConfigureAwait(false);
        return NoContent();
    }

    /// <summary>What the invitation link shows. Open to anyone with the link, with a per-address limit.</summary>
    [HttpGet("{token}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.InvitationPreview)]
    public async Task<ActionResult<InvitationPreview>> Preview(string token, CancellationToken ct) =>
        Ok(await acceptance.PreviewAsync(token, ct).ConfigureAwait(false));

    [HttpPost("{token}/accept")]
    [Authorize]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AcceptedInvitation>> Accept(string token, CancellationToken ct) =>
        Ok(await acceptance.AcceptByTokenAsync(token, ct).ConfigureAwait(false));
}
