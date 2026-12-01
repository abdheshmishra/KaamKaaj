using System.Text.Json;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Step values kept in an application's DraftJson column. Re-review rounds keep all their changes here until staff
/// approve them; first rounds keep only the experience years here until submit.
/// The property names are stored in the database as JSON, so they must not be renamed.
/// </summary>
internal sealed class ApplicationDraft
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public DraftPersonal? Personal { get; set; }

    public List<Guid>? ServiceIds { get; set; }

    public int? ExperienceYears { get; set; }

    public Dictionary<Guid, decimal>? Rates { get; set; }

    public List<int>? WardIds { get; set; }

    public List<DayView>? Weekly { get; set; }

    public DraftCompany? Company { get; set; }

    public static ApplicationDraft ReadFrom(ProviderApplication application) =>
        application.DraftJson is null
            ? new ApplicationDraft()
            : JsonSerializer.Deserialize<ApplicationDraft>(application.DraftJson, JsonOptions) ?? new ApplicationDraft();

    public void SaveTo(ProviderApplication application) =>
        application.DraftJson = JsonSerializer.Serialize(this, JsonOptions);
}
