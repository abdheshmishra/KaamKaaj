using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class SelectInspectionRequestValidator : AbstractValidator<SelectInspectionRequest>
{
    public SelectInspectionRequestValidator()
    {
        RuleFor(x => x.PaymentMethod).NotEmpty().WithErrorCode("REQUIRED")
            .Must(method => method is null || Enum.TryParse<PaymentMethod>(method, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE");
    }
}
