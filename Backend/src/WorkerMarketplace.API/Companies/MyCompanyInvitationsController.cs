using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Companies.Contracts;

namespace WorkerMarketplace.API.Companies;

/// <summary>Joining a company from the banner in the app, without the SMS link.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/me/company-invitations")]
[Produces("application/json")]
public sealed class MyCompanyInvitationsController(InvitationAcceptanceService acceptance) : ControllerBase
{
    [HttpPost("{invitationId:guid}/accept")]
    [Authorize]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AcceptedInvitation>> Accept(Guid invitationId, CancellationToken ct) =>
        Ok(await acceptance.AcceptInAppAsync(invitationId, ct).ConfigureAwait(false));
}
