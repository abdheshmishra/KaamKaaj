namespace WorkerMarketplace.Application.Customers.Contracts;

/// <summary>One saved address. <c>etag</c> is in the body because lists return many addresses at once.</summary>
public sealed record AddressView(
    Guid AddressId,
    string Label,
    AddressWard Ward,
    string StreetLandmark,
    decimal? Latitude,
    decimal? Longitude,
    bool HasPin,
    bool IsDefault,
    string Etag);

/// <summary>
/// Where the address is. <c>isEnabled = false</c> means the area is not served now: the address can be kept but not
/// used for a booking.
/// </summary>
public sealed record AddressWard(
    int WardId,
    int WardNo,
    MunicipalityRef Municipality,
    DistrictRef District,
    bool IsEnabled);

public sealed record MunicipalityRef(int MunicipalityId, string Name);

public sealed record DistrictRef(int DistrictId, string Name);

public sealed record AddressList(IReadOnlyList<AddressView> Items);
