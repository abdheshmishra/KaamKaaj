using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>
/// Signs 15-minute access tokens (HMAC-SHA256) with the claims from API_CONTRACT §2:
/// <c>sub</c> (user publicId), <c>sid</c> (session publicId), <c>role</c> (active role), <c>perm</c>, <c>lang</c>.
/// The internal numeric user Id is never put in a token.
/// </summary>
internal sealed class JwtAccessTokenIssuer(IOptions<AuthOptions> options, IClock clock) : IAccessTokenIssuer
{
    public AccessToken Issue(AccessTokenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var o = options.Value;
        var now = clock.UtcNow.UtcDateTime;
        var expires = now.AddMinutes(o.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(AuthClaims.Subject, request.UserId.ToString()),
            new(AuthClaims.Session, request.SessionId.ToString()),
            new(AuthClaims.Role, request.ActiveRole.ToString()),
            new(AuthClaims.Language, request.Language),
        };
        claims.AddRange(request.Permissions.Select(p => new Claim(AuthClaims.Permission, p)));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.Issuer,
            Audience = o.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(SigningKey(o), SecurityAlgorithms.HmacSha256),
        });
        return new AccessToken(token, expires);
    }

    public static SymmetricSecurityKey SigningKey(AuthOptions o) => new(Encoding.UTF8.GetBytes(o.SigningKey));
}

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
