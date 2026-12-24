using FluentValidation;
using WorkerMarketplace.Application.Catalog.Validators;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust.Validators;

/// <summary>Shared rules for case text fields.</summary>
internal static class CaseInputRules
{
    public static readonly string[] Parties = ["Customer", "Provider", "Both"];

    public static bool Between(string? text, int min, int max) => text is not null && text.Trim().Length >= min && text.Trim().Length <= max;
}

public sealed class CaseSearchRequestValidator : AbstractValidator<CaseSearchRequest>
{
    public CaseSearchRequestValidator()
    {
        RuleFor(x => x.Q).Must(q => CaseInputRules.Between(q, 2, 100)).WithErrorCode("MIN_LENGTH")
            .WithMessage("Type at least 2 characters.");
        AdminSearchRules.Paging(this, x => x.Page, x => x.PageSize);
        RuleFor(x => x.Filters!.Type).Must(AdminSearchRules.AllOf<CaseType>).WithErrorCode("INVALID_VALUE")
            .When(x => x.Filters is not null);
    }
}

public sealed class CaseNoteRequestValidator : AbstractValidator<CaseNoteRequest>
{
    public CaseNoteRequestValidator() =>
        RuleFor(x => x.Body).Must(b => CaseInputRules.Between(b, 1, 2000)).WithErrorCode("REQUIRED")
            .WithMessage("Write a note of up to 2,000 characters.");
}

public sealed class CaseInfoRequestValidator : AbstractValidator<CaseInfoRequest>
{
    public CaseInfoRequestValidator(Abstractions.IClock clock)
    {
        RuleFor(x => x.To).Must(t => t is not null && CaseInputRules.Parties.Contains(t)).WithErrorCode("INVALID_VALUE")
            .WithMessage("Choose Customer, Provider or Both.");
        RuleFor(x => x.Message).Must(m => CaseInputRules.Between(m, 10, 1000)).WithErrorCode("REQUIRED")
            .WithMessage("Write the question in 10 to 1,000 characters.");
        RuleFor(x => x.DueDate).Must(d => d is null || d >= NepalCalendar.Today(clock)).WithErrorCode("IN_THE_PAST");
    }
}

public sealed class CaseRejectRequestValidator : AbstractValidator<CaseRejectRequest>
{
    public CaseRejectRequestValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}

public sealed class CaseCloseRequestValidator : AbstractValidator<CaseCloseRequest>
{
    public CaseCloseRequestValidator() =>
        RuleFor(x => x.OutcomeNote).Must(n => CaseInputRules.Between(n, 10, 1000)).WithErrorCode("REQUIRED")
            .WithMessage("Tell the person how it ended, in 10 to 1,000 characters.");
}

public sealed class CaseAssignRequestValidator : AbstractValidator<CaseAssignRequest>
{
    public CaseAssignRequestValidator()
    {
        RuleFor(x => x.AgentId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class CaseBulkAssignRequestValidator : AbstractValidator<CaseBulkAssignRequest>
{
    public CaseBulkAssignRequestValidator()
    {
        RuleFor(x => x.CaseIds).NotEmpty().WithErrorCode("REQUIRED")
            .Must(ids => ids is null || ids.Count <= AdminCaseService.MaxBulk).WithErrorCode("TOO_MANY")
            .WithMessage($"Assign up to {AdminCaseService.MaxBulk} cases at a time.");
        RuleFor(x => x.AgentId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class CaseResolveRequestValidator : AbstractValidator<CaseResolveRequest>
{
    public CaseResolveRequestValidator()
    {
        RuleFor(x => x.ReasonToParties).Must(r => CaseInputRules.Between(r, 10, 1000)).WithErrorCode("REQUIRED")
            .WithMessage("Explain the decision to both sides in 10 to 1,000 characters.");
        RuleFor(x => x.InternalNote).MaximumLength(2000).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class CaseRecommendRequestValidator : AbstractValidator<CaseRecommendRequest>
{
    public CaseRecommendRequestValidator() =>
        RuleFor(x => x.Reasoning).Must(r => CaseInputRules.Between(r, 10, 1000)).WithErrorCode("REQUIRED")
            .WithMessage("Explain the recommendation in 10 to 1,000 characters.");
}

public sealed class CaseEscalateRequestValidator : AbstractValidator<CaseEscalateRequest>
{
    public CaseEscalateRequestValidator()
    {
        CatalogInputRules.RequireReason(this, x => x.Reason);
        RuleFor(x => x.Reason!.Code).NotEmpty().WithErrorCode("REQUIRED").OverridePropertyName("reason.code")
            .When(x => x.Reason is not null);
    }
}
