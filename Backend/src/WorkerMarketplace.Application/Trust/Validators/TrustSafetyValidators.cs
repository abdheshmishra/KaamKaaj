using System.Text.RegularExpressions;
using FluentValidation;
using WorkerMarketplace.Application.Catalog.Validators;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust.Validators;

public sealed partial class AdminFlagCreateRequestValidator : AbstractValidator<AdminFlagCreateRequest>
{
    public AdminFlagCreateRequestValidator()
    {
        RuleFor(x => x).Must(x => x.SubjectUserId is not null || x.ProviderId is not null || x.BookingId is not null)
            .WithErrorCode("REQUIRED").WithMessage("Choose a person, a provider or a booking.")
            .OverridePropertyName("subjectUserId");
        RuleFor(x => x.FlagType).NotEmpty().WithErrorCode("REQUIRED")
            .Must(t => t is null || FlagTypeFormat().IsMatch(t.Trim())).WithErrorCode("INVALID_FORMAT")
            .WithMessage("Use lower-case words joined by hyphens, for example off-platform-payment.");
        RuleFor(x => x.Severity).NotEmpty().WithErrorCode("REQUIRED")
            .Must(s => s is null || (Enum.TryParse<FraudFlagSeverity>(s, false, out var v) && Enum.IsDefined(v)))
            .WithErrorCode("INVALID_VALUE");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    private static partial Regex FlagTypeFormat();
}

public sealed class AdminFlagNoteRequestValidator : AbstractValidator<AdminFlagNoteRequest>
{
    public AdminFlagNoteRequestValidator() =>
        RuleFor(x => x.Body).Must(b => CaseInputRules.Between(b, 1, 1000)).WithErrorCode("REQUIRED")
            .WithMessage("Write a note of up to 1,000 characters.");
}

public sealed class AdminFlagCloseRequestValidator : AbstractValidator<AdminFlagCloseRequest>
{
    public AdminFlagCloseRequestValidator()
    {
        RuleFor(x => x.Outcome).NotEmpty().WithErrorCode("REQUIRED")
            .Must(o => o is null or "Dismissed" or "Actioned").WithErrorCode("INVALID_VALUE");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

public sealed class AdminReviewSearchRequestValidator : AbstractValidator<AdminReviewSearchRequest>
{
    public AdminReviewSearchRequestValidator()
    {
        RuleFor(x => x.Q).Must(q => CaseInputRules.Between(q, 2, 100)).WithErrorCode("MIN_LENGTH")
            .WithMessage("Type at least 2 characters.");
        AdminSearchRules.Paging(this, x => x.Page, x => x.PageSize);
        RuleFor(x => x.Filters!.Status)
            .Must(s => s is null || s.All(v => v is "Visible" or "Hidden")).WithErrorCode("INVALID_VALUE")
            .When(x => x.Filters is not null);
    }
}

/// <summary>Hiding needs a reason code (checked against the review-hide list by the service) and text.</summary>
public sealed class AdminReviewActionRequestValidator : AbstractValidator<AdminReviewActionRequest>
{
    public AdminReviewActionRequestValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}
