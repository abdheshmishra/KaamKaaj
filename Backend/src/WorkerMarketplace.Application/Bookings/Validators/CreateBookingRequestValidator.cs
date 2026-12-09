using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings.Validators;

public sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    /// <summary>Photos a customer can send with a booking request.</summary>
    public const int MaxPhotos = 5;

    public CreateBookingRequestValidator()
    {
        Include(new BookingPreviewRequestValidator());
        RuleFor(x => x.Description).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(2000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UploadIds).Must(ids => ids is null || ids.Count <= MaxPhotos).WithErrorCode("TOO_MANY_FILES")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithErrorCode("DUPLICATE_VALUE");
        RuleFor(x => x.PaymentMethod).NotEmpty().WithErrorCode("REQUIRED")
            .Must(method => method is null || Enum.TryParse<PaymentMethod>(method, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.ExpectedEstimatedTotal).NotNull().WithErrorCode("REQUIRED");
    }
}
