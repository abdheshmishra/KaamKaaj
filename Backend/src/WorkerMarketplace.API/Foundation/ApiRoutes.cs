namespace WorkerMarketplace.API.Foundation;

/// <summary>Route building blocks. The API version is part of the path, e.g. <c>/api/v1/bookings</c>.</summary>
public static class ApiRoutes
{
    /// <summary>Prefix for every controller route: <c>[Route(ApiRoutes.Prefix + "/bookings")]</c>.</summary>
    public const string Prefix = "api/v{version:apiVersion}";

    public const string HealthLive = "/health/live";
    public const string HealthReady = "/health/ready";
}
