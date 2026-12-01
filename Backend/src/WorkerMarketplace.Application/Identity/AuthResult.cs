using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Result of a sign-in or refresh; the API decides whether the refresh token goes in the body or a cookie.
/// </summary>
public sealed record AuthResult(TokenBundle Tokens, string RefreshToken, ClientApp App)
{
    public bool IsWebApp => App is ClientApp.CustomerWeb or ClientApp.ProviderWeb or ClientApp.AdminWeb;
}
