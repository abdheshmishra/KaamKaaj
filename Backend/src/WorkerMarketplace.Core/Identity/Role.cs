namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.Roles — seeded reference data, no standard columns.</summary>
public sealed class Role
{
    public RoleId Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}
