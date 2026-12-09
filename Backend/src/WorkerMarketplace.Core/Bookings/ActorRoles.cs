namespace WorkerMarketplace.Core.Bookings;

/// <summary>Who did something to a booking, as written in its status history.</summary>
public static class ActorRoles
{
    public const string Customer = "Customer";
    public const string Provider = "Provider";
    public const string CompanyAdmin = "CompanyAdmin";
    public const string Member = "Member";
    public const string Support = "Support";
    public const string Admin = "Admin";
    public const string System = "System";

    public static readonly IReadOnlyList<string> All =
        [Customer, Provider, CompanyAdmin, Member, Support, Admin, System];
}
