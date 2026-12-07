using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Customers;
using WorkerMarketplace.Application.Customers.Contracts;

namespace WorkerMarketplace.API.Customers;

/// <summary>The signed-in user's name, email, language and photo. Every role has one.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/me/profile")]
[Produces("application/json")]
[Authorize]
public sealed class MyProfileController(UserProfileService profiles) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<UserProfileView>> Get(CancellationToken ct)
    {
        var profile = await profiles.GetAsync(ct).ConfigureAwait(false);
        Response.SetETag(profile.Etag);
        return Ok(profile);
    }

    [HttpPut]
    public async Task<ActionResult<UserProfileView>> Update(UserProfileInput input,
        [FromServices] IValidator<UserProfileInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var profile = await profiles.UpdateAsync(input, Request.IfMatch(), ct).ConfigureAwait(false);
        Response.SetETag(profile.Etag);
        return Ok(profile);
    }
}
