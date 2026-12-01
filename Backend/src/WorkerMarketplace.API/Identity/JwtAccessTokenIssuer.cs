using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>
/// Signs short-lived access tokens (HMAC-SHA256) with these claims: <c>sub</c> (user publicId), <c>sid</c> (session
/// publicId), <c>role</c> (active role), <c>perm</c> and <c>lang</c>. The internal numeric user Id is never put in a
/// token.
/// </summary>
internal sealed class JwtAccessTokenIssuer(IOptions<AuthOptions> options, IClock clock) : IAccessTokenIssuer
{
    public AccessToken Issue(AccessTokenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = options.Value;
        var now = clock.UtcNow.UtcDateTime;
        var expires = now.AddMinutes(settings.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(AuthClaims.Subject, request.UserId.ToString()),
            new(AuthClaims.Session, request.SessionId.ToString()),
            new(AuthClaims.Role, request.ActiveRole.ToString()),
            new(AuthClaims.Language, request.Language),
        };
        claims.AddRange(request.Permissions.Select(code => new Claim(AuthClaims.Permission, code)));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(SigningKey(settings), SecurityAlgorithms.HmacSha256),
        });
        return new AccessToken(token, expires);
    }

    public static SymmetricSecurityKey SigningKey(AuthOptions settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey));
    }
}
