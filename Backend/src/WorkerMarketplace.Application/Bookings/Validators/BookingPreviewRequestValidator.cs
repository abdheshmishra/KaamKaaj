using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Bookings.Validators;

/// <summary>
/// The fields every booking request needs. Quantity rules depend on the service and are checked later.
/// </summary>
public sealed class BookingPreviewRequestValidator : AbstractValidator<BookingPreviewRequest>
{
    public BookingPreviewRequestValidator()
    {
        RuleFor(x => x.ServiceId).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.ProviderId).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.AddressId).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.SlotStartUtc).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.SlotEndUtc).NotNull().WithErrorCode("REQUIRED")
            .GreaterThan(x => x.SlotStartUtc).When(x => x.SlotStartUtc is not null).WithErrorCode("INVALID_VALUE");
    }
}
