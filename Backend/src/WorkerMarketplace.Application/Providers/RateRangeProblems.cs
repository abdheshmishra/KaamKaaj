using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Collects rates that are outside their service's allowed range, so that all of them are reported in one error
/// together with the allowed ranges.
/// </summary>
internal sealed class RateRangeProblems
{
    private readonly Dictionary<string, string[]> fieldErrors = [];
    private readonly List<object> allowedRanges = [];

    public void Add(string field, Service service)
    {
        fieldErrors[field] = [ProviderErrors.RateOutOfRange];
        allowedRanges.Add(new { serviceId = service.PublicId, minPrice = service.MinPrice, maxPrice = service.MaxPrice });
    }

    public void ThrowIfAny()
    {
        if (fieldErrors.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderErrors.RateOutOfRange,
                    "A rate is outside the allowed range.", fieldErrors)
                .WithDetail("allowedRanges", allowedRanges);
        }
    }
}
