using FluentValidation;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Validators;

public sealed class TermsAcceptanceRequestValidator : AbstractValidator<TermsAcceptanceRequest>
{
    /// <summary>The provider agreement is accepted when an application is submitted, not here.</summary>
    private static readonly string[] DocumentTypes =
        [nameof(TermsDocumentType.Terms), nameof(TermsDocumentType.Privacy)];

    public TermsAcceptanceRequestValidator()
    {
        RuleFor(x => x.Acceptances).NotEmpty().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Acceptances).ChildRules(document =>
        {
            document.RuleFor(d => d.DocumentType).NotEmpty().WithErrorCode("REQUIRED")
                .Must(type => type is null || DocumentTypes.Contains(type)).WithErrorCode("INVALID_VALUE");
            document.RuleFor(d => d.DocumentVersion).NotEmpty().WithErrorCode("REQUIRED")
                .MaximumLength(20).WithErrorCode("MAX_LENGTH");
        });
        RuleFor(x => x.AgeConfirmed18).Equal(true).WithErrorCode("REQUIRED");
    }
}
