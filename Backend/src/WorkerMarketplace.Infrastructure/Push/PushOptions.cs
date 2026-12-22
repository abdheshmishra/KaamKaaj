namespace WorkerMarketplace.Infrastructure.Push;

/// <summary>Push settings (section <c>Push</c>). The access token, when used, lives in user-secrets, never in Git.</summary>
public sealed class PushOptions
{
    public const string Section = "Push";

    /// <summary>Expo's push endpoint.</summary>
    public Uri ExpoUrl { get; set; } = new("https://exp.host/--/api/v2/push/send");

    /// <summary>Optional Expo access token (only when "enhanced push security" is turned on in the Expo project).</summary>
    public string? ExpoAccessToken { get; set; }
}
