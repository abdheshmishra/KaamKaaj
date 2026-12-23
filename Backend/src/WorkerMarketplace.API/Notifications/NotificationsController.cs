using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Notifications;

/// <summary>
/// My notifications (API §10, C-27). The apps see their own side (customer app: customer notifications, provider app:
/// provider ones); the website sees both, or one with <c>?side=customer|provider</c>.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/notifications")]
[Produces("application/json")]
[Authorize]
public sealed class NotificationsController(NotificationService notifications, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NotificationPage>> List([FromQuery] string? cursor, [FromQuery] int? limit,
        [FromQuery] bool unreadOnly, [FromQuery] string? side, CancellationToken ct)
    {
        var userId = UserId();
        var forSide = await notifications.SideForAsync(userId, SessionId(), side, ct).ConfigureAwait(false);
        return Ok(await notifications.ListAsync(userId, forSide, unreadOnly, cursor, limit, ct).ConfigureAwait(false));
    }

    [HttpPost("{notificationId:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Read(Guid notificationId, CancellationToken ct)
    {
        await notifications.MarkReadAsync(UserId(), notificationId, ct).ConfigureAwait(false);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<ActionResult<ReadAllResult>> ReadAll([FromBody] ReadAllRequest? request, [FromQuery] string? side,
        CancellationToken ct)
    {
        var userId = UserId();
        var forSide = await notifications.SideForAsync(userId, SessionId(), side, ct).ConfigureAwait(false);
        return Ok(await notifications.MarkAllReadAsync(userId, forSide, request, ct).ConfigureAwait(false));
    }

    private long UserId() => currentUser.UserId ?? throw IdentityErrors.SignInRequired();

    private Guid? SessionId() => Guid.TryParse(User.FindFirst(AuthClaims.Session)?.Value, out var id) ? id : null;
}
