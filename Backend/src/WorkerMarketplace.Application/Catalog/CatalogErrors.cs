using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>Error codes and errors of the catalog admin screens.</summary>
public static class CatalogErrors
{
    public const string NepaliNameRequired = "NEPALI_NAME_REQUIRED";
    public const string PriceRangeRequired = "PRICE_RANGE_REQUIRED";
    public const string CategoryInactive = "CATEGORY_INACTIVE";
    public const string PreviewOutdated = "PREVIEW_OUTDATED";

    /// <summary>422 VALIDATION_FAILED on one field, with code INVALID_FORMAT.</summary>
    internal static AppException Validation(string field, string message) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message,
            new Dictionary<string, string[]> { [field] = ["INVALID_FORMAT"] });

    /// <summary>422 with the given code, listing what is missing per field.</summary>
    internal static AppException Blocked(Dictionary<string, string[]> errors, string code, string message) =>
        new(ErrorKind.BusinessRule, code, message, errors);

    /// <summary>422: an active category or service must keep its Nepali name.</summary>
    internal static AppException NepaliNameNeeded(string code, string message) =>
        Blocked(new Dictionary<string, string[]> { ["nameNe"] = [NepaliNameRequired] }, code, message);

    internal static AppException UnknownCategory() => Validation("categoryId", "Unknown category.");
}
