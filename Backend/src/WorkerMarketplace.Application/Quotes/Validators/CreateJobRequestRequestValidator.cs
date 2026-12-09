using FluentValidation;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Validators;

/// <summary>The shape of a request for quotes. Times in the past and the address are checked by the service.</summary>
public sealed class CreateJobRequestRequestValidator : AbstractValidator<CreateJobRequestRequest>
{
    public CreateJobRequestRequestValidator(IOptions<QuoteOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var maxPhotos = options.Value.MaxPhotos;
        RuleFor(x => x.ServiceId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.AddressId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Description).NotEmpty().WithErrorCode("REQUIRED")
            .Must(text => text is null || text.Trim().Length >= 10).WithErrorCode("MIN_LENGTH")
            .MaximumLength(2000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UploadIds).Must(ids => ids is null || ids.Count <= maxPhotos).WithErrorCode("TOO_MANY_FILES")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithErrorCode("DUPLICATE_VALUE");
        RuleFor(x => x.PreferredFromUtc).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.PreferredToUtc).NotNull().WithErrorCode("REQUIRED")
            .Must((input, to) => to is null || input.PreferredFromUtc is null || to >= input.PreferredFromUtc)
            .WithErrorCode("INVALID_RANGE");
        RuleFor(x => x.PreferredTimeOfDay)
            .Must(value => value is null || Enum.TryParse<PreferredTimeOfDay>(value, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.BudgetMin).GreaterThan(0).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.BudgetMax).GreaterThan(0).WithErrorCode("INVALID_VALUE")
            .Must((input, max) => max is null || input.BudgetMin is null || input.BudgetMin <= max)
            .WithErrorCode("INVALID_RANGE");
    }
}
