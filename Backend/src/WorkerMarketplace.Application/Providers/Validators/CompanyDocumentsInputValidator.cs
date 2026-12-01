using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class CompanyDocumentsInputValidator : AbstractValidator<CompanyDocumentsInput>
{
    public CompanyDocumentsInputValidator()
    {
        RuleFor(x => x.RegistrationCertificateUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.PanVatCertificateUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.AuthorityLetterUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ConsentGiven).Equal(true).WithErrorCode("REQUIRED");
    }
}
