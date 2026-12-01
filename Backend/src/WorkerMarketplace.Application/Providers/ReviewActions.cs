using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>What a reviewer can do next with an application in a given status.</summary>
internal static class ReviewActions
{
    public static List<string> For(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Submitted => ["startReview"],
        ApplicationStatus.UnderReview => ["approve", "requestChanges", "reject", "recordCheck"],
        _ => [],
    };
}
