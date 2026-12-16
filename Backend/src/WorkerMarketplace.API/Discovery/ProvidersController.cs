using System.Globalization;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Discovery.Contracts;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.API.Discovery;

/// <summary>Finding providers and looking at their public profiles. No sign-in needed.</summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[Route(ApiRoutes.Prefix + "/providers")]
[Produces("application/json")]
public sealed class ProvidersController(ProviderSearchService search, PublicProviderService publicProfiles,
    ReviewService reviews)
    : ControllerBase
{
    private const int DefaultSearchLimit = 20;
    private const int MaxSearchLimit = 100;
    private const int DefaultFreeSlotsLimit = 5;
    private const int MaxFreeSlotsLimit = 20;

    /// <summary>
    /// Providers who can do the service in the ward at the chosen time. Filters: type, minRating (3 or 4), minPrice,
    /// maxPrice, badges (all of the listed labels). Sort: recommended, rating or price.
    /// </summary>
    [HttpGet("search")]
    [EnableRateLimiting(RateLimits.ProviderSearch)]
    public async Task<ActionResult<ProviderSearchResult>> Search(
        [FromQuery] Guid? serviceId,
        [FromQuery] int? wardId,
        [FromQuery] DateTimeOffset? slotStartUtc,
        [FromQuery] DateTimeOffset? slotEndUtc,
        [FromQuery] int? quantity,
        [FromQuery] string? type,
        [FromQuery] int? minRating,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] string? badges,
        [FromQuery] string? sort,
        [FromQuery] int? limit,
        [FromQuery] string? cursor,
        CancellationToken ct)
    {
        if (minRating is not (null or 3 or 4))
        {
            throw QueryErrors.QueryInvalid("minRating", "INVALID_VALUE");
        }

        if (limit is < 1 or > MaxSearchLimit)
        {
            throw QueryErrors.QueryInvalid("limit", "OUT_OF_RANGE");
        }

        var query = new ProviderSearchQuery(
            Required(serviceId, "serviceId"),
            Required(wardId, "wardId"),
            Required(slotStartUtc, "slotStartUtc").UtcDateTime,
            Required(slotEndUtc, "slotEndUtc").UtcDateTime,
            quantity,
            ParseOptional<ProviderType>(type, "type"),
            minRating,
            minPrice,
            maxPrice,
            ParseBadges(badges),
            ParseOptional<SearchSort>(sort, "sort") ?? SearchSort.Recommended,
            limit ?? DefaultSearchLimit,
            cursor);
        return Ok(await search.SearchAsync(query, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));
    }

    [HttpGet("{providerId:guid}")]
    public async Task<ActionResult<PublicProviderProfile>> Profile(Guid providerId, CancellationToken ct) =>
        Ok(await publicProfiles.GetAsync(providerId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    /// <summary>The provider's visible reviews, newest first, with the rating summary.</summary>
    [HttpGet("{providerId:guid}/reviews")]
    public async Task<ActionResult<PublicReviewPage>> Reviews(Guid providerId, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await reviews.PublicAsync(providerId, cursor, limit, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    /// <summary>The provider's next free start times for a service in a ward, between two local dates.</summary>
    [HttpGet("{providerId:guid}/availability")]
    [EnableRateLimiting(RateLimits.ProviderSearch)]
    public async Task<ActionResult<ProviderFreeSlots>> Availability(Guid providerId,
        [FromQuery] Guid? serviceId,
        [FromQuery] int? wardId,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] int? limit,
        [FromQuery] int? quantity,
        CancellationToken ct)
    {
        if (limit is < 1 or > MaxFreeSlotsLimit)
        {
            throw QueryErrors.QueryInvalid("limit", "OUT_OF_RANGE");
        }

        var slots = await publicProfiles.FreeSlotsAsync(providerId, Required(serviceId, "serviceId"),
            Required(wardId, "wardId"), ParseDate(from, "from"), ParseDate(to, "to"),
            limit ?? DefaultFreeSlotsLimit, quantity, ct).ConfigureAwait(false);
        return Ok(slots);
    }

    private static T Required<T>(T? value, string field) where T : struct =>
        value ?? throw QueryErrors.QueryInvalid(field, "REQUIRED");

    internal static DateOnly ParseDate(string? text, string field)
    {
        if (string.IsNullOrEmpty(text))
        {
            throw QueryErrors.QueryInvalid(field, "REQUIRED");
        }

        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw QueryErrors.QueryInvalid(field, "INVALID_FORMAT");
    }

    private static TEnum? ParseOptional<TEnum>(string? text, string field) where TEnum : struct, Enum
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        return Enum.TryParse<TEnum>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw QueryErrors.QueryInvalid(field, "INVALID_VALUE");
    }

    /// <summary>"IdVerified,SkillChecked" — the labels a customer can filter by.</summary>
    private static List<BadgeType> ParseBadges(string? text)
    {
        var allowed = new[] { BadgeType.IdVerified, BadgeType.BusinessVerified, BadgeType.SkillChecked };
        var badges = new List<BadgeType>();
        foreach (var name in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Enum.TryParse<BadgeType>(name, ignoreCase: true, out var badge) || !allowed.Contains(badge))
            {
                throw QueryErrors.QueryInvalid("badges", "INVALID_VALUE");
            }

            badges.Add(badge);
        }

        return badges;
    }
}
