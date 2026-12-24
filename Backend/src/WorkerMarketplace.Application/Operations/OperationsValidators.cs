using System.Text.RegularExpressions;
using FluentValidation;
using WorkerMarketplace.Application.Catalog.Validators;
using WorkerMarketplace.Application.Operations.Settings;
using WorkerMarketplace.Application.Trust.Validators;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Operations;

public sealed class SettingsSaveRequestValidator : AbstractValidator<SettingsSaveRequest>
{
    public SettingsSaveRequestValidator()
    {
        RuleFor(x => x.Group).Must(SettingsService.IsGroup).WithErrorCode("INVALID_VALUE")
            .WithMessage("Choose a settings group.");
        RuleFor(x => x.Changes).NotEmpty().WithErrorCode("REQUIRED").WithMessage("Change at least one setting.")
            .Must(c => c is null || c.Count <= SettingsCatalog.All.Count).WithErrorCode("TOO_MANY")
            .Must(c => c is null || c.Select(x => x.Key).Distinct().Count() == c.Count).WithErrorCode("DUPLICATE_KEY")
            .WithMessage("Each setting can appear once.");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

public sealed class AdminAreaChangeRequestValidator : AbstractValidator<AdminAreaChangeRequest>
{
    public AdminAreaChangeRequestValidator()
    {
        RuleFor(x => x).Must(x => (x.WardIds is { Count: > 0 }) ^ (x.MunicipalityId is not null))
            .WithErrorCode("CHOOSE_ONE").WithMessage("Choose wards or one municipality, not both.")
            .OverridePropertyName("wardIds");
        RuleFor(x => x.WardIds).Must(w => w is null || w.Count <= 100).WithErrorCode("TOO_MANY");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

public sealed partial class AdminReasonCreateRequestValidator : AbstractValidator<AdminReasonCreateRequest>
{
    public AdminReasonCreateRequestValidator()
    {
        RuleFor(x => x.ListCode).Must(l => l is not null && ReasonLists.All.Contains(l)).WithErrorCode("INVALID_VALUE")
            .WithMessage("Choose a reason list.");
        RuleFor(x => x.Code).NotEmpty().WithErrorCode("REQUIRED")
            .Must(c => c is null || (c.Length <= 50 && CodeFormat().IsMatch(c))).WithErrorCode("INVALID_FORMAT")
            .WithMessage("Use lower-case words joined by hyphens, up to 50 characters.");
        RuleFor(x => x.LabelEn).Must(l => CaseInputRules.Between(l, 1, 150)).WithErrorCode("REQUIRED")
            .WithMessage("Write the English label, up to 150 characters.");
        RuleFor(x => x.LabelNe).Must(l => CaseInputRules.Between(l, 1, 150)).WithErrorCode("REQUIRED")
            .WithMessage("Write the Nepali label, up to 150 characters.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000).When(x => x.SortOrder is not null).WithErrorCode("OUT_OF_RANGE");
    }

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
    private static partial Regex CodeFormat();
}

public sealed class AdminReasonUpdateRequestValidator : AbstractValidator<AdminReasonUpdateRequest>
{
    public AdminReasonUpdateRequestValidator()
    {
        RuleFor(x => x.LabelEn).Must(l => CaseInputRules.Between(l, 1, 150)).When(x => x.LabelEn is not null)
            .WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.LabelNe).Must(l => CaseInputRules.Between(l, 1, 150)).When(x => x.LabelNe is not null)
            .WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000).When(x => x.SortOrder is not null).WithErrorCode("OUT_OF_RANGE");
    }
}
