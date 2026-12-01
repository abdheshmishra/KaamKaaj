namespace WorkerMarketplace.Application.Companies;

/// <summary>Company settings, read from the "Companies" configuration section.</summary>
public sealed class CompanyOptions
{
    public const string Section = "Companies";

    /// <summary>Days an invitation link stays valid.</summary>
    public int InvitationExpiryDays { get; set; } = 7;

    /// <summary>
    /// Start of the invitation link sent by SMS, for example "https://app.example.com". The link is this address
    /// followed by "/invite/{token}". When empty, the API's own public address is used.
    /// </summary>
    public string InvitationLinkBaseUrl { get; set; } = "";
}
