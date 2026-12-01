using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Test-only endpoints, one per access rule, so the tests can check each policy on its own.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/test-policy")]
public sealed class PolicyProbeController : ControllerBase
{
    [HttpGet("no-attribute")]
    public IActionResult NoAttribute() => Ok();

    [HttpGet("signed-in")]
    [Authorize]
    public IActionResult SignedIn() => Ok();

    [HttpGet("suspended-ok")]
    [Authorize]
    [AllowWhenSuspended]
    public IActionResult SuspendedOk() => Ok();

    [HttpGet("customer")]
    [Authorize(Policy = AccessPolicies.Customer)]
    public IActionResult Customer() => Ok();

    [HttpPost("create-booking")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [BlockWhenRestricted]
    public IActionResult CreateBooking() => Ok();

    [HttpGet("provider")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public IActionResult Provider() => Ok();

    [HttpGet("company-member")]
    [Authorize(Policy = AccessPolicies.CompanyMember)]
    public IActionResult CompanyMember() => Ok();

    [HttpGet("applicant")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public IActionResult Applicant() => Ok();

    [HttpGet("staff-kyc")]
    [Authorize(Policy = AccessPolicies.StaffPrefix + "kyc.review")]
    public IActionResult StaffKyc() => Ok();

    [HttpGet("support")]
    [Authorize(Policy = AccessPolicies.Support)]
    public IActionResult Support() => Ok();
}
