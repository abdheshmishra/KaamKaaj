using FluentValidation;
using WorkerMarketplace.Application.Identity.Contracts;

namespace WorkerMarketplace.Application.Identity.Validators;

/// <summary>Input rules for PUT /auth/me/active-role.</summary>
public sealed class SwitchRoleRequestValidator : AbstractValidator<SwitchRoleRequest>
{
    public SwitchRoleRequestValidator()
    {
        RuleFor(x => x.Role).NotNull().WithErrorCode("REQUIRED");
    }
}
