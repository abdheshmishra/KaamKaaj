using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Common;

/// <summary>422 answers that point at one field, e.g. <c>wardId: AREA_NOT_ENABLED</c>.</summary>
internal static class FieldErrors
{
    public static AppException Invalid(string field, string code,
        string message = "Please check the highlighted fields.") =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message,
            new Dictionary<string, string[]> { [field] = [code] });
}
