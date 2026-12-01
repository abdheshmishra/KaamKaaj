using FluentValidation;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>Input rules for reordering categories.</summary>
public sealed class ReorderRequestValidator : AbstractValidator<ReorderRequest>
{
    public ReorderRequestValidator()
    {
        RuleFor(x => x.OrderedIds).NotEmpty().WithErrorCode("REQUIRED");
    }
}
