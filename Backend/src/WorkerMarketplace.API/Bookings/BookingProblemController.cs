using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.API.Bookings;

/// <summary>
/// Reporting a problem with the work, which opens a dispute case and puts the booking on hold. For the customer or
/// the provider (individual worker or company admin); company members tell their company admin.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/bookings")]
[Produces("application/json")]
[Authorize]
public sealed class BookingProblemController(BookingProblemService problems) : ControllerBase
{
    [HttpPost("{bookingId:guid}/report-problem")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ProblemReported>> ReportProblem(Guid bookingId, ReportProblemRequest input,
        [FromServices] IValidator<ReportProblemRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await problems.ReportAsync(bookingId, input, ct).ConfigureAwait(false));
    }
}
