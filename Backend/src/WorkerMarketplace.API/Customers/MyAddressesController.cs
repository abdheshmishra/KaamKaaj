using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Customers;
using WorkerMarketplace.Application.Customers.Contracts;

namespace WorkerMarketplace.API.Customers;

/// <summary>The customer's saved addresses, used when booking.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/me/addresses")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.Customer)]
public sealed class MyAddressesController(AddressService addresses) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AddressList>> List(CancellationToken ct) =>
        Ok(await addresses.ListAsync(ct).ConfigureAwait(false));

    [HttpGet("{addressId:guid}")]
    public async Task<ActionResult<AddressView>> Get(Guid addressId, CancellationToken ct)
    {
        var address = await addresses.GetAsync(addressId, ct).ConfigureAwait(false);
        Response.SetETag(address.Etag);
        return Ok(address);
    }

    [HttpPost]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AddressView>> Add(AddressInput input,
        [FromServices] IValidator<AddressInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var address = await addresses.AddAsync(input, ct).ConfigureAwait(false);
        Response.SetETag(address.Etag);
        Response.Headers.Location = $"/api/v1/me/addresses/{address.AddressId}";
        return StatusCode(StatusCodes.Status201Created, address);
    }

    [HttpPut("{addressId:guid}")]
    public async Task<ActionResult<AddressView>> Update(Guid addressId, AddressInput input,
        [FromServices] IValidator<AddressInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var address = await addresses.UpdateAsync(addressId, input, Request.IfMatch(), ct).ConfigureAwait(false);
        Response.SetETag(address.Etag);
        return Ok(address);
    }

    [HttpDelete("{addressId:guid}")]
    public async Task<IActionResult> Delete(Guid addressId, CancellationToken ct)
    {
        await addresses.DeleteAsync(addressId, ct).ConfigureAwait(false);
        return NoContent();
    }
}
