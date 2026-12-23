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
        // A pin is somewhere in Nepal (a box around the country, D-102): catches a phone's location abroad or a slip.
        RuleFor(x => x.Latitude).InclusiveBetween(NepalSouth, NepalNorth).WithErrorCode("PIN_OUTSIDE_NEPAL")
            .When(x => x.Latitude is not null && x.Longitude is not null);
        RuleFor(x => x.Longitude).InclusiveBetween(NepalWest, NepalEast).WithErrorCode("PIN_OUTSIDE_NEPAL")
            .When(x => x.Latitude is not null && x.Longitude is not null);
        RuleFor(x => x.Longitude).NotNull().When(x => x.Latitude is not null).WithErrorCode("PIN_INCOMPLETE");
    }

    private const decimal NepalSouth = 26.3m, NepalNorth = 30.5m, NepalWest = 80.0m, NepalEast = 88.3m;

    private static bool HasAtMostSixDecimals(decimal? value) =>
        value is not { } number || decimal.Round(number, 6) == number;
}
