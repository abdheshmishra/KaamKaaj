using System.Linq.Expressions;
using FluentValidation;
using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Catalog.Validators;

/// <summary>Input rules shared by the catalog validators.</summary>
internal static class CatalogInputRules
{
    /// <summary>Empty, or a non-negative amount with at most two decimals and below 100 million.</summary>
    public static bool IsMoney(decimal? value) =>
        value is null || (value >= 0 && decimal.Round(value.Value, 2) == value.Value && value <= 99_999_999m);

    /// <summary>A reason is required, with 10 to 1,000 characters of text.</summary>
    public static void RequireReason<T>(AbstractValidator<T> validator, Expression<Func<T, ReasonBlock?>> reason)
    {
        validator.RuleFor(reason).NotNull().WithErrorCode("REQUIRED");
        validator.RuleFor(reason)
            .Must(block => block?.Text is { } text && text.Trim().Length is >= 10 and <= 1000)
            .WithErrorCode("REQUIRED")
            .OverridePropertyName("reason.text");
    }
}
