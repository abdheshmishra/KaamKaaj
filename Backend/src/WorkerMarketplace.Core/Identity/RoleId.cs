namespace WorkerMarketplace.Core.Identity;

/// <summary>Fixed role IDs. idn.Roles is seeded with these values; the database does not generate them.</summary>
public enum RoleId : short
{
    Customer = 1,
    IndividualWorker = 2,
    CompanyAdmin = 3,
    CompanyMember = 4,
    Admin = 5,
    SupportAgent = 6,
}
