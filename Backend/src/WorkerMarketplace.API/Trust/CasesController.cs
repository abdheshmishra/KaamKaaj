using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Application.Trust.Contracts;

namespace WorkerMarketplace.API.Trust;

/// <summary>
/// Complaints, no-show reports, disputes and support contacts, seen by the people involved. Suspended users can
/// still contact support and follow their cases; the service refuses other case types for them.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/cases")]
[Produces("application/json")]
[Authorize]
[AllowWhenSuspended]
public sealed class CasesController(CaseService cases) : ControllerBase
{
    [HttpPost]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseRaised>> Raise(RaiseCaseRequest input,
        [FromServices] IValidator<RaiseCaseRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var raised = await cases.RaiseAsync(input, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, raised);
    }

    [HttpGet]
    public async Task<ActionResult<BookingPage<CaseListItem>>> List([FromQuery] string? status,
        [FromQuery] string? side, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await cases.ListAsync(status, side, cursor, limit, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    [HttpGet("categories")]
    public async Task<ActionResult<CaseCategories>> Categories(CancellationToken ct) =>
        Ok(await cases.CategoryListAsync(RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("{caseId:guid}")]
    public async Task<ActionResult<CaseDetail>> Get(Guid caseId, CancellationToken ct) =>
        Ok(await cases.GetAsync(caseId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpPost("{caseId:guid}/messages")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseMessagesAdded>> AddMessage(Guid caseId, CaseMessageRequest input,
        [FromServices] IValidator<CaseMessageRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var added = await cases.AddMessageAsync(caseId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, added);
    }
}
