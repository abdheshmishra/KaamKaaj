using FluentValidation;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>Input rules for reordering the services of a category.</summary>
public sealed class ServiceReorderRequestValidator : AbstractValidator<ServiceReorderRequest>
{
    public ServiceReorderRequestValidator()
    {
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.OrderedIds).NotEmpty().WithErrorCode("REQUIRED");
    }
}
