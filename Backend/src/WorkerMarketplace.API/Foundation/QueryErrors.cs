using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Foundation;

/// <summary>Errors for bad query-string values, shared by every controller that reads filters from the URL.</summary>
internal static class QueryErrors
{
    /// <summary>422 VALIDATION_FAILED for a bad query-string value.</summary>
    internal static AppException QueryInvalid(string field, string code) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the request.",
            new Dictionary<string, string[]> { [field] = [code] });
}
