using System.Text.Json;
using FluentValidation;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Foundation;

/// <summary>Runs the FluentValidation rules for a request body; problems become 422 VALIDATION_FAILED (API_CONTRACT §5).</summary>
internal static class RequestValidation
{
    public static async Task ValidateOrThrowAsync<T>(this IValidator<T> validator, T request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(validator);
        var result = await validator.ValidateAsync(request, ct).ConfigureAwait(false);
        if (result.IsValid)
        {
            return;
        }

        var errors = result.Errors
            .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorCode).Distinct().ToArray());
        throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.", errors);
    }
}
