using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.API.Providers;

/// <summary>Provider sign-up for the applicant: start, save each step, submit.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/provider-applications")]
[Produces("application/json")]
public sealed class ProviderApplicationsController(
    ProviderApplicationService applications,
    ApplicationStepsService steps,
    ApplicationSubmissionService submission) : ProviderControllerBase
{
    /// <summary>Start an application: Individual, Company, Member or IdChange.</summary>
    [HttpPost]
    [Authorize]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ApplicationView>> Start(StartApplicationRequest request,
        [FromServices] IValidator<StartApplicationRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var view = await applications.StartAsync(request.Type!.Value, ct).ConfigureAwait(false);
        SetETag(view.Etag);
        return Created($"/api/v1/provider-applications/{view.ApplicationId}", view);
    }

    [HttpGet("me")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<MyApplications>> Mine(CancellationToken ct) =>
        Ok(await applications.MineAsync(ct).ConfigureAwait(false));

    [HttpGet("{applicationId:guid}")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Get(Guid applicationId, CancellationToken ct)
    {
        var view = await applications.GetAsync(applicationId, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/personal")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Personal(Guid applicationId, PersonalInput input,
        [FromServices] IValidator<PersonalInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SavePersonalAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/documents")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Documents(Guid applicationId, DocumentsInput input,
        [FromServices] IValidator<DocumentsInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SaveDocumentsAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/services")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Services(Guid applicationId, ServicesInput input,
        [FromServices] IValidator<ServicesInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SaveServicesAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/rates")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Rates(Guid applicationId, RatesInput input,
        [FromServices] IValidator<RatesInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SaveRatesAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/areas")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Areas(Guid applicationId, AreasInput input,
        [FromServices] IValidator<AreasInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SaveAreasAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/availability")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Availability(Guid applicationId, AvailabilityInput input,
        [FromServices] IValidator<AvailabilityInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SaveAvailabilityAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/company")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> Company(Guid applicationId, CompanyInput input,
        [FromServices] IValidator<CompanyInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SaveCompanyAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPut("{applicationId:guid}/company-documents")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    public async Task<ActionResult<ApplicationView>> CompanyDocuments(Guid applicationId, CompanyDocumentsInput input,
        [FromServices] IValidator<CompanyDocumentsInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var view = await steps.SaveCompanyDocumentsAsync(applicationId, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }

    [HttpPost("{applicationId:guid}/submit")]
    [Authorize(Policy = AccessPolicies.ProviderApplicant)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ApplicationView>> Submit(Guid applicationId, SubmitApplicationRequest request,
        [FromServices] IValidator<SubmitApplicationRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var view = await submission.SubmitAsync(applicationId, request, ct).ConfigureAwait(false);
        return OkWithETag(view, view.Etag);
    }
}
