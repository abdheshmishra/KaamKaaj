using FluentValidation;
using WorkerMarketplace.Application.Customers.Contracts;

namespace WorkerMarketplace.Application.Customers.Validators;

public sealed class AddressInputValidator : AbstractValidator<AddressInput>
{
    public AddressInputValidator()
    {
        RuleFor(x => x.Label).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.WardId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.StreetLandmark).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(300).WithErrorCode("MAX_LENGTH");

        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).WithErrorCode("OUT_OF_RANGE")
            .Must(HasAtMostSixDecimals).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).WithErrorCode("OUT_OF_RANGE")
            .Must(HasAtMostSixDecimals).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.Latitude).NotNull().When(x => x.Longitude is not null).WithErrorCode("PIN_INCOMPLETE");
        RuleFor(x => x.Longitude).NotNull().When(x => x.Latitude is not null).WithErrorCode("PIN_INCOMPLETE");
    }

    private static bool HasAtMostSixDecimals(decimal? value) =>
        value is not { } number || decimal.Round(number, 6) == number;
}
