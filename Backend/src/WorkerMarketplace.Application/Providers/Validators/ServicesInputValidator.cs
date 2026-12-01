using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class ServicesInputValidator : AbstractValidator<ServicesInput>
{
    public static readonly string[] EvidenceKinds = ["SkillCertificate", "PastWorkPhoto"];

    public ServicesInputValidator()
    {
        RuleFor(x => x.Services).NotEmpty().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Services).Must(pick => pick.ServiceId is not null).WithErrorCode("REQUIRED");
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 60).When(x => x.ExperienceYears is not null)
            .WithErrorCode("OUT_OF_RANGE");
        RuleForEach(x => x.Evidence)
            .Must(evidence => evidence.UploadId is not null && EvidenceKinds.Contains(evidence.Kind))
            .WithErrorCode("INVALID_FORMAT");
    }
}
