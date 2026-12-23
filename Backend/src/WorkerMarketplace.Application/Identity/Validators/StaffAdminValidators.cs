using FluentValidation;
using WorkerMarketplace.Application.Catalog.Validators;
using WorkerMarketplace.Application.Identity.Contracts;

namespace WorkerMarketplace.Application.Identity.Validators;

public sealed class StaffCreateInputValidator : AbstractValidator<StaffCreateInput>
{
    public StaffCreateInputValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithErrorCode("REQUIRED")
            .Must(n => n!.Trim().Length is >= 2 and <= 150).When(x => !string.IsNullOrWhiteSpace(x.FullName))
            .WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.Email).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(256).WithErrorCode("INVALID_LENGTH")
            .EmailAddress().WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.PhoneNumber).NotEmpty().WithErrorCode("REQUIRED")
            .Must(p => PhoneNumber.TryNormalise(p, out _)).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithErrorCode("INVALID_PHONE");
        RuleFor(x => x.Role).NotEmpty().WithErrorCode("REQUIRED")
            .Must(r => r is StaffRoles.Admin or StaffRoles.SupportAgent).When(x => !string.IsNullOrWhiteSpace(x.Role))
            .WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.Permissions).NotNull().WithErrorCode("REQUIRED");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

public sealed class StaffUpdateInputValidator : AbstractValidator<StaffUpdateInput>
{
    public StaffUpdateInputValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithErrorCode("REQUIRED")
            .Must(n => n!.Trim().Length is >= 2 and <= 150).When(x => !string.IsNullOrWhiteSpace(x.FullName))
            .WithErrorCode("INVALID_LENGTH");
        RuleFor(x => x.PhoneNumber).NotEmpty().WithErrorCode("REQUIRED")
            .Must(p => PhoneNumber.TryNormalise(p, out _)).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithErrorCode("INVALID_PHONE");
        RuleFor(x => x.Permissions).NotNull().WithErrorCode("REQUIRED");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

public sealed class StaffReasonInputValidator : AbstractValidator<StaffReasonInput>
{
    public StaffReasonInputValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}
