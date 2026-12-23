using System.Globalization;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.API.Payments;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Operations;

/// <summary>
/// The audit log (§13, AD-14). Needs <c>audit.view</c>. Read only: the log has no edit or delete endpoints.
/// An IP address or free text is searched with POST, never put in a URL.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "audit.view")]
[Route(ApiRoutes.Prefix + "/admin/audit-logs")]
[Produces("application/json")]
public sealed class AdminAuditLogsController(AuditLogQueries audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AuditLogPage>> List([FromQuery] Guid? actorId, [FromQuery] string? action,
        [FromQuery] string? targetType, [FromQuery] string? targetId, [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await audit.ListAsync(new AuditLogFilter(actorId, action, targetType, targetId, from, to),
            ProviderMoneyController.PageOf(page), ProviderMoneyController.SizeOf(pageSize), ct).ConfigureAwait(false));

    [HttpPost("search")]
    public async Task<ActionResult<AuditLogPage>> Search(AuditLogSearch search, CancellationToken ct) =>
        Ok(await audit.SearchAsync(search, ProviderMoneyController.PageOf(search.Page),
            ProviderMoneyController.SizeOf(search.PageSize), ct).ConfigureAwait(false));

    [HttpGet("{id}")]
    public async Task<ActionResult<AuditLogDetail>> Detail(string id, CancellationToken ct) =>
        long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? Ok(await audit.DetailAsync(number, ct).ConfigureAwait(false))
            : throw AppException.NotFound();
}
