using WorkerMarketplace.Application.Realtime;

namespace WorkerMarketplace.API.Realtime;

/// <summary>Live updates: SignalR, the connection list and the publisher the outbox worker uses (D-097).</summary>
internal static class RealtimeSetup
{
    public const string HubPath = "/hubs/realtime";

    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR(options => options.EnableDetailedErrors = false);
        services.AddSingleton<ConnectionRegistry>();
        services.AddSingleton<IRealtimePublisher, SignalRRealtimePublisher>();
        return services;
    }

    public static WebApplication MapRealtime(this WebApplication app)
    {
        app.MapHub<RealtimeHub>(HubPath);
        return app;
    }
}
