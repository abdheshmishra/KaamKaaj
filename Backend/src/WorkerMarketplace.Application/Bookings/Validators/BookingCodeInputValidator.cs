using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Identity;

namespace WorkerMarketplace.Application.Bookings.Validators;

/// <summary>Six digits; Devanagari digits are accepted too.</summary>
public sealed class BookingCodeInputValidator : AbstractValidator<BookingCodeInput>
{
    public BookingCodeInputValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithErrorCode("REQUIRED")
            .Must(IsSixDigits).WithErrorCode("INVALID_FORMAT");
    }

    private static bool IsSixDigits(string? code) =>
        code is null
        || (Secrets.NormaliseDigits(code) is { Length: OtpOptions.CodeLength } digits
            && digits.All(char.IsAsciiDigit));
}
