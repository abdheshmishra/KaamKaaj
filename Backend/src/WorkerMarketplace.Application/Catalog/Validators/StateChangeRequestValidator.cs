using FluentValidation;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.Application.Catalog.Validators;

/// <summary>Input rules for activating or deactivating a category or service.</summary>
public sealed class StateChangeRequestValidator : AbstractValidator<StateChangeRequest>
{
    public StateChangeRequestValidator()
    {
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}
