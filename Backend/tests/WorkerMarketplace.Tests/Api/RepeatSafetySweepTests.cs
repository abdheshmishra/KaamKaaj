using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.API.Foundation;

namespace WorkerMarketplace.Tests.Api;

/// <summary>
/// The repeat-safety sweep of step 11.2 (D-124, NFR-REL-001): every POST the API has needs an Idempotency-Key, so a
/// retried request (a phone on a weak network, a double tap) can never do the action twice — the stored first answer
/// is returned instead. The few POSTs that can't or needn't use a key are listed here with the reason. What a repeat
/// actually does is tested in ApiFoundationTests and, at the very same moment, in the race tests.
/// </summary>
public sealed class RepeatSafetySweepTests : IClassFixture<TestApiFactory>
{
    /// <summary>POSTs without an Idempotency-Key, and why that is safe.</summary>
    private static readonly Dictionary<string, string> WithoutKey = new(StringComparer.Ordinal)
    {
        // Read only: searches and previews send their filters in the body (never in the address), nothing changes.
        ["POST admin/audit-logs/search"] = "search",
        ["POST admin/bookings/search"] = "search",
        ["POST admin/cases/search"] = "search",
        ["POST admin/kyc-applications/search"] = "search",
        ["POST admin/payments/search"] = "search",
        ["POST admin/providers/search"] = "search",
        ["POST admin/reviews/search"] = "search",
        ["POST admin/users/search"] = "search",
        ["POST admin/cases/{id:guid}/resolve/preview"] = "preview",
        ["POST admin/pricing-rules/{serviceId:guid}/preview"] = "preview",
        ["POST bookings/price-preview"] = "preview",
        ["POST admin/users/{id:guid}/reveal-phone"] = "a read; every reveal is audited on purpose",

        // Signing in: there is no signed-in user to store an answer for. Codes are single-use and rate-limited,
        // refresh tokens rotate (an old one ends the session), logging out twice changes nothing.
        ["POST auth/send-otp"] = "sign-in",
        ["POST auth/verify-otp"] = "sign-in",
        ["POST auth/refresh"] = "sign-in",
        ["POST auth/logout"] = "sign-in",
        ["POST auth/staff/login"] = "sign-in",
        ["POST auth/staff/password"] = "sign-in",

        // Safe by their own id: a chat message carries clientMessageId (a retried send is one message, ChatTests);
        // a payment company's callback carries its transaction id (repeats post nothing, OnlinePaymentTests).
        ["POST bookings/{bookingId:guid}/messages"] = "clientMessageId",
        ["POST payments/webhook/{provider}"] = "the payment company's transaction id",

        // Naturally repeat-safe: marking as read twice leaves it read.
        ["POST bookings/{bookingId:guid}/messages/read"] = "mark as read",
        ["POST notifications/{notificationId:guid}/read"] = "mark as read",
        ["POST notifications/read-all"] = "mark as read",

        // Development only: the test payment company's pay / fail page (D-105).
        ["POST test-gateway/checkout/{checkoutId}/{outcome}"] = "development only",
    };

    private readonly TestApiFactory _factory;

    public RepeatSafetySweepTests(TestApiFactory factory) => _factory = factory;

    [Fact]
    public void Every_post_needs_an_idempotency_key_or_is_listed_with_the_reason()
    {
        var missing = new List<string>();
        foreach (var endpoint in _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [];
            if (!methods.Contains("POST") || endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not { } action)
            {
                continue;
            }

            var route = "POST " + (endpoint.RoutePattern.RawText ?? "").Replace("api/v{version:apiVersion}/", "", StringComparison.Ordinal);
            var hasKey = action.FilterDescriptors.Any(f => f.Filter is RequireIdempotencyKeyAttribute)
                || action.EndpointMetadata.OfType<RequireIdempotencyKeyAttribute>().Any();
            if (!hasKey && !WithoutKey.ContainsKey(route) && !IsTestOnly(route))
            {
                missing.Add(route);
            }
        }

        Assert.True(missing.Count == 0, "POST without an Idempotency-Key:" + Environment.NewLine
            + string.Join(Environment.NewLine, missing.Order()));
    }

    /// <summary>Controllers that exist only inside these tests.</summary>
    private static bool IsTestOnly(string route) =>
        route.StartsWith("POST test-only", StringComparison.Ordinal) || route.StartsWith("POST test-policy", StringComparison.Ordinal);

    [Fact]
    public void Every_listed_exception_still_exists()
    {
        var routes = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(e => "POST " + (e.RoutePattern.RawText ?? "").Replace("api/v{version:apiVersion}/", "", StringComparison.Ordinal))
            .ToHashSet();
        Assert.All(WithoutKey.Keys, route => Assert.Contains(route, routes));
    }
}
