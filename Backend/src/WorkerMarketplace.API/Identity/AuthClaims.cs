namespace WorkerMarketplace.API.Identity;

/// <summary>Claim names used in access tokens and on the signed-in user.</summary>
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Session = "sid";
    public const string Role = "role";
    public const string Permission = "perm";
    public const string Language = "lang";

    /// <summary>Added on the server after the token is checked; never part of the token itself.</summary>
    public const string InternalUserId = "wm:uid";
}
