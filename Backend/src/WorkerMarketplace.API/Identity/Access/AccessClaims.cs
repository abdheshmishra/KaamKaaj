namespace WorkerMarketplace.API.Identity.Access;

/// <summary>
/// Server-side facts about the signed-in user, added after the token is checked (never part of the token).
/// </summary>
public static class AccessClaims
{
    public const string Status = "wm:status";
    public const string IsStaff = "wm:staff";
    public const string HeldRole = "wm:holds";
    public const string CurrentPermission = "wm:can";
}
