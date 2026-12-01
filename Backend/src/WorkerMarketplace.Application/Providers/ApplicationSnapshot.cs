using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// The values an application currently holds (draft values over live rows) and what each step still needs.
/// </summary>
internal sealed class ApplicationSnapshot
{
    public Provider? Provider { get; init; }

    public bool IsReReview { get; init; }

    public DraftPersonal? Personal { get; init; }

    public List<KycDocument> Documents { get; init; } = [];

    public List<Service> Services { get; init; } = [];

    public int? ExperienceYears { get; init; }

    /// <summary>Rate and rate status per internal service id.</summary>
    public Dictionary<int, (decimal? Rate, RateStatus Status)> Rates { get; init; } = [];

    public List<int> WardIds { get; init; } = [];

    public List<DayView> Weekly { get; init; } = [];

    public DraftCompany? Company { get; init; }

    /// <summary>Problem codes per step; an empty list means the step is complete.</summary>
    public Dictionary<string, List<string>> Problems { get; } = [];
}
