namespace WorkerMarketplace.Application.Customers.Contracts;

/// <summary>Body of POST and PUT /me/addresses. The map pin is optional: both numbers or neither.</summary>
public sealed record AddressInput(
    string? Label,
    int? WardId,
    string? StreetLandmark,
    decimal? Latitude,
    decimal? Longitude,
    bool? IsDefault);
