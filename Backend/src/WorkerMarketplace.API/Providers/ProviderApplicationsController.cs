using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Providers;

namespace WorkerMarketplace.API.Providers;

/// <summary>Provider sign-up (KYC applications) for the applicant (API_AUTH_CATALOG_PROVIDERS §6).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/provider-applications")]
[Produces("application/json")]
public sealed class ProviderApplicationsController(ProviderApplications applications) : ControllerBase
{
    /// <summary>Start an application: Individual, Company, Member or IdChange.</summary>
    [HttpPost]
    [Authorize]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ApplicationView>> Start(StartApplicationRequest request,
        [FromServices] IValidator<StartApplicationRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var view = await applications.StartAsync(request.Type!.Value, ct).ConfigureAwait(false);
        Response.Headers.ETag = Quote(view.Etag);
        return Created($"/api/v1/provider-applications/{view.ApplicationId}", view);
    }

    [HttpGet("me")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<MyApplications>> Mine(CancellationToken ct) =>
        Ok(await applications.MineAsync(ct).ConfigureAwait(false));

    [HttpGet("{applicationId:guid}")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public Task<ActionResult<ApplicationView>> Get(Guid applicationId, CancellationToken ct) =>
        Respond(applications.GetAsync(applicationId, ct));

    [HttpPut("{applicationId:guid}/personal")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Personal(Guid applicationId, PersonalInput input,
        [FromServices] IValidator<PersonalInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SavePersonalAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPut("{applicationId:guid}/documents")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Documents(Guid applicationId, DocumentsInput input,
        [FromServices] IValidator<DocumentsInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SaveDocumentsAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPut("{applicationId:guid}/services")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Services(Guid applicationId, ServicesInput input,
        [FromServices] IValidator<ServicesInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SaveServicesAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPut("{applicationId:guid}/rates")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Rates(Guid applicationId, RatesInput input,
        [FromServices] IValidator<RatesInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SaveRatesAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPut("{applicationId:guid}/areas")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Areas(Guid applicationId, AreasInput input,
        [FromServices] IValidator<AreasInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SaveAreasAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPut("{applicationId:guid}/availability")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Availability(Guid applicationId, AvailabilityInput input,
        [FromServices] IValidator<AvailabilityInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SaveAvailabilityAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPut("{applicationId:guid}/company")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Company(Guid applicationId, CompanyInput input,
        [FromServices] IValidator<CompanyInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SaveCompanyAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPut("{applicationId:guid}/company-documents")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> CompanyDocuments(Guid applicationId, CompanyDocumentsInput input,
        [FromServices] IValidator<CompanyDocumentsInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return await Respond(applications.SaveCompanyDocumentsAsync(applicationId, input, IfMatch, ct)).ConfigureAwait(false);
    }

    [HttpPost("{applicationId:guid}/submit")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ApplicationView>> Submit(Guid applicationId, SubmitApplicationRequest request,
        [FromServices] IValidator<SubmitApplicationRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return await Respond(applications.SubmitAsync(applicationId, request, ct)).ConfigureAwait(false);
    }

    private string? IfMatch => Request.Headers.IfMatch.ToString() is { Length: > 0 } value ? value : null;

    private async Task<ActionResult<ApplicationView>> Respond(Task<ApplicationView> work)
    {
        var view = await work.ConfigureAwait(false);
        Response.Headers.ETag = Quote(view.Etag);
        return Ok(view);
    }

    private static string Quote(string etag) => "\"" + etag + "\"";
}
