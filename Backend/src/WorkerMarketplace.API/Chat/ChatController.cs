using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Chat;
using WorkerMarketplace.Application.Chat.Contracts;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Chat;

/// <summary>
/// The booking chat (API §9). Signed-in customers and provider people only — staff get 403, suspended users are
/// stopped by the default rule; restricted users can still chat. Whether someone belongs to a chat is the booking's
/// party rule, checked by the service (others get 404).
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix)]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.Marketplace)]
public sealed class ChatController(ChatService chat) : ControllerBase
{
    /// <summary>My conversations; without <c>side</c>, the app's side (the website shows both).</summary>
    [HttpGet("messages/threads")]
    public async Task<ActionResult<ChatThreadPage>> Threads([FromQuery] string? side, [FromQuery] string? cursor,
        [FromQuery] int? limit, [FromServices] NotificationService notifications,
        [FromServices] ICurrentUser currentUser, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw IdentityErrors.SignInRequired();
        var session = Guid.TryParse(User.FindFirst(AuthClaims.Session)?.Value, out var id) ? id : (Guid?)null;
        var forSide = await notifications.SideForAsync(userId, session, side, ct).ConfigureAwait(false);
        return Ok(await chat.ThreadsAsync(forSide?.ToString(), cursor, limit, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));
    }

    [HttpGet("messages/report-reasons")]
    public async Task<ActionResult<IReadOnlyList<ChatReportReason>>> ReportReasons(CancellationToken ct) =>
        Ok(await chat.ReportReasonsAsync(RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("bookings/{bookingId:guid}/messages")]
    public async Task<ActionResult<ChatMessagePage>> Messages(Guid bookingId, [FromQuery] string? cursor,
        [FromQuery] int? limit, [FromQuery] Guid? afterMessageId, CancellationToken ct) =>
        Ok(await chat.MessagesAsync(bookingId, cursor, limit, afterMessageId, ct).ConfigureAwait(false));

    /// <summary>201 for a new message; 200 with the first one when the same <c>clientMessageId</c> is sent again.</summary>
    [HttpPost("bookings/{bookingId:guid}/messages")]
    public async Task<ActionResult<ChatMessageView>> Send(Guid bookingId, SendChatMessageRequest input,
        [FromServices] IValidator<SendChatMessageRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var (message, created) = await chat.SendAsync(bookingId, input, ct).ConfigureAwait(false);
        return created ? StatusCode(StatusCodes.Status201Created, message) : Ok(message);
    }

    [HttpPost("bookings/{bookingId:guid}/messages/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Read(Guid bookingId, MarkChatReadRequest input,
        [FromServices] IValidator<MarkChatReadRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        await chat.MarkReadAsync(bookingId, input, ct).ConfigureAwait(false);
        return NoContent();
    }

    [HttpPost("messages/{messageId:guid}/report")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ChatMessageReported>> Report(Guid messageId, ReportChatMessageRequest input,
        [FromServices] IValidator<ReportChatMessageRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await chat.ReportAsync(messageId, input, ct).ConfigureAwait(false));
    }
}
