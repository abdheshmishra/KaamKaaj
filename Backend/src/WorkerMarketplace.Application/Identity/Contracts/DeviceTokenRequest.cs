namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Body of PUT /me/device-tokens: this phone's push address (an Expo push token).</summary>
public sealed record DeviceTokenRequest(string? Token, string? Platform, string? App);

/// <summary>Body of POST /me/device-tokens/disable.</summary>
public sealed record DisableDeviceTokenRequest(string? Token);

/// <summary>Reply to PUT /me/device-tokens.</summary>
public sealed record DeviceTokenRegistered(bool Registered, DateTime LastSeenAtUtc);
