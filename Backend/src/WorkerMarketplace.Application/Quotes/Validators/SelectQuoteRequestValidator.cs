using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class SelectQuoteRequestValidator : AbstractValidator<SelectQuoteRequest>
{
    public SelectQuoteRequestValidator()
    {
        RuleFor(x => x.VersionNo).NotNull().WithErrorCode("REQUIRED")
            .GreaterThan(0).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.PaymentMethod).NotEmpty().WithErrorCode("REQUIRED")
            .Must(method => method is null || Enum.TryParse<PaymentMethod>(method, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE");
    }
}
