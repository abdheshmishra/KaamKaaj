using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Creates the tokens handed out for a session: a signed access token and a new refresh token.</summary>
public sealed class SessionTokenFactory(IAccessTokenIssuer accessTokens)
{
    /// <summary>Builds the token answer for a session; the refresh token is the one just created.</summary>
    public TokenBundle CreateBundle(User user, UserSession session, RoleId activeRole,
        IReadOnlyList<string> permissions, string refreshToken, RefreshToken refreshRow)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(refreshRow);

        var tokenRequest = new AccessTokenRequest(user.PublicId, session.PublicId, activeRole, user.PreferredLanguage,
            permissions);
        var accessToken = accessTokens.Issue(tokenRequest);
        return new TokenBundle
        {
            AccessToken = accessToken.Token,
            AccessTokenExpiresAtUtc = accessToken.ExpiresAtUtc,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshRow.ExpiresAt,
            SessionId = session.PublicId,
        };
    }

    /// <summary>
    /// A new random refresh token and the row that stores its hash (the token itself is never stored).
    /// </summary>
    public static (string Token, RefreshToken Row) NewRefreshToken(UserSession session, Guid familyId,
        DateTime expiresAtUtc)
    {
        ArgumentNullException.ThrowIfNull(session);

        var token = Secrets.NewRefreshToken();
        var row = new RefreshToken
        {
            SessionId = session.Id,
            UserId = session.UserId,
            TokenHash = Secrets.HashToken(token),
            FamilyId = familyId,
            ExpiresAt = RoundDownToMilliseconds(expiresAtUtc),
        };
        return (token, row);
    }

    // Stored with millisecond precision (datetime2(3)); rounding now makes every response show the same value.
    private static DateTime RoundDownToMilliseconds(DateTime value) =>
        new(value.Ticks - (value.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
}
