using WorkerMarketplace.Core.Communication;

namespace WorkerMarketplace.Application.Notifications;

/// <summary>
/// The apps' links for a notification's website path (D-091): <c>workermarketplace://booking/{id}</c> in the customer
/// app, <c>workermarketplace-provider://work/job/{id}</c> in the provider app. Paths the apps have no screen for give
/// null (the tap just opens the app).
/// </summary>
public static class NotificationLinks
{
    public static string? AppUrl(NotificationSide side, string? deepLink)
    {
        if (string.IsNullOrEmpty(deepLink))
        {
            return null;
        }

        var parts = deepLink.Trim('/').Split('/');
        string? path = (side, parts) switch
        {
            (NotificationSide.Customer, ["bookings", var id]) => $"booking/{id}",
            (NotificationSide.Customer, ["bookings", var id, "review"]) => $"booking/{id}/review",
            (NotificationSide.Customer, ["bookings", var id, "check"]) => $"booking/{id}/check",
            (NotificationSide.Customer, ["bookings", var id, "quotes"]) => $"booking/{id}/prices",
            (NotificationSide.Customer, ["bookings", var id, "chat"]) => $"booking/{id}/chat",
            (NotificationSide.Customer, ["quotes", var id]) => $"quotes/{id}",
            (NotificationSide.Provider, ["work", "jobs", var id]) => $"work/job/{id}",
            (NotificationSide.Provider, ["work", "jobs", var id, "chat"]) => $"work/job/{id}/chat",
            (NotificationSide.Provider, ["work", "requests", var id]) => $"work/request/{id}",
            (_, ["cases", var id]) => $"cases/{id}",
            _ => null,
        };
        if (path is null)
        {
            return null;
        }

        return (side == NotificationSide.Customer ? "workermarketplace://" : "workermarketplace-provider://") + path;
    }
}
