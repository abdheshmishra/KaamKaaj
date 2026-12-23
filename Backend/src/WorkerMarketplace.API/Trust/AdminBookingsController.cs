using System.Globalization;
using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.API.Payments;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.API.Trust;

/// <summary>Admin booking pages (§8, AD-08): list, search, detail, cancel and manual completion. No chat here.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/bookings")]
[Produces("application/json")]
public sealed class AdminBookingsController(AdminBookingService bookings) : ControllerBase
{
    private const string View = AccessPolicies.StaffPrefix + "bookings.view";
    private static readonly string[] Sorts =
    [
        "createdAtUtc:desc", "createdAtUtc:asc", "slotStartUtc:asc", "slotStartUtc:desc", "completedAtUtc:asc",
        "completedAtUtc:desc",
    ];

    [HttpGet]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminBookingList>> List(
        [FromQuery] string? status, [FromQuery] string? type, [FromQuery] int? categoryId, [FromQuery] int? serviceId,
        [FromQuery] int? wardId, [FromQuery] int? municipalityId, [FromQuery] string? providerType,
        [FromQuery] string? paymentMethod, [FromQuery] string? createdFrom, [FromQuery] string? createdTo,
        [FromQuery] string? scheduledFrom, [FromQuery] string? scheduledTo, [FromQuery] string? completedFrom,
        [FromQuery] string? completedTo, [FromQuery] string? cancelledFrom, [FromQuery] string? cancelledTo,
        [FromQuery] int? awaitingConfirmationHours, [FromQuery] int? unassignedWithinHours, [FromQuery] bool? hasOpenCase,
        [FromQuery] bool? unpaidCancellationFee, [FromQuery] bool? active, [FromQuery] int? page, [FromQuery] int? pageSize,
        [FromQuery] string? sort, CancellationToken ct)
    {
        if (sort is not null && !Sorts.Contains(sort))
        {
            throw QueryErrors.QueryInvalid("sort", "INVALID_VALUE");
        }

        if (awaitingConfirmationHours is < 1 or > 24 * 30)
        {
            throw QueryErrors.QueryInvalid("awaitingConfirmationHours", "OUT_OF_RANGE");
        }

        if (unassignedWithinHours is < 1 or > 24 * 30)
        {
            throw QueryErrors.QueryInvalid("unassignedWithinHours", "OUT_OF_RANGE");
        }

        var filter = new AdminBookingFilter
        {
            Status = AdminQuery.Many<BookingStatus>(status, "status"),
            Type = AdminQuery.Many<BookingType>(type?.Replace('|', ','), "type"),
            CategoryId = categoryId,
            ServiceId = serviceId,
            WardId = wardId,
            MunicipalityId = municipalityId,
            ProviderType = AdminQuery.One<ProviderType>(providerType, "providerType"),
            PaymentMethod = AdminQuery.One<PaymentMethod>(paymentMethod, "paymentMethod"),
            CreatedFrom = Date(createdFrom, "createdFrom"),
            CreatedTo = Date(createdTo, "createdTo"),
            ScheduledFrom = Date(scheduledFrom, "scheduledFrom"),
            ScheduledTo = Date(scheduledTo, "scheduledTo"),
            CompletedFrom = Date(completedFrom, "completedFrom"),
            CompletedTo = Date(completedTo, "completedTo"),
            CancelledFrom = Date(cancelledFrom, "cancelledFrom"),
            CancelledTo = Date(cancelledTo, "cancelledTo"),
            AwaitingConfirmationHours = awaitingConfirmationHours,
            UnassignedWithinHours = unassignedWithinHours,
            HasOpenCase = hasOpenCase,
            UnpaidCancellationFee = unpaidCancellationFee,
            Active = active,
            Sort = sort ?? "createdAtUtc:desc",
            Page = ProviderMoneyController.PageOf(page),
            PageSize = ProviderMoneyController.SizeOf(pageSize),
        };
        CheckRange(filter.CreatedFrom, filter.CreatedTo, "createdTo");
        CheckRange(filter.ScheduledFrom, filter.ScheduledTo, "scheduledTo");
        CheckRange(filter.CompletedFrom, filter.CompletedTo, "completedTo");
        CheckRange(filter.CancelledFrom, filter.CancelledTo, "cancelledTo");
        return Ok(await bookings.ListAsync(filter, ct).ConfigureAwait(false));
    }

    /// <summary>Free-text search; the text travels in the body so it never appears in URLs or request logs.</summary>
    [HttpPost("search")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminBookingList>> Search(BookingSearchRequest request,
        [FromServices] IValidator<BookingSearchRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await bookings.SearchAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminBookingDetail>> Detail(Guid id, CancellationToken ct)
    {
        var detail = await bookings.DetailAsync(id, StaffViews.Of(User), ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = AccessPolicies.StaffPrefix + "bookings.cancel")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminCancelled>> Cancel(Guid id, AdminCancelRequest request,
        [FromServices] IValidator<AdminCancelRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await bookings.CancelAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/complete-manual")]
    [Authorize(Policy = AccessPolicies.StaffPrefix + "bookings.complete-manual")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ManuallyCompleted>> CompleteManual(Guid id, CompleteManualRequest request,
        [FromServices] IValidator<CompleteManualRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await bookings.CompleteManualAsync(id, request, ct).ConfigureAwait(false));
    }

    private static DateOnly? Date(string? text, string field) =>
        string.IsNullOrEmpty(text) ? null
        : DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date
        : throw QueryErrors.QueryInvalid(field, "INVALID_FORMAT");

    private static void CheckRange(DateOnly? from, DateOnly? to, string field)
    {
        if (from is not null && to is not null && to < from)
        {
            throw QueryErrors.QueryInvalid(field, "DATE_RANGE_INVALID");
        }
    }
}
