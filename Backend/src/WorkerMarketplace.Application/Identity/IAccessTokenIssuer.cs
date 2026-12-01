namespace WorkerMarketplace.Application.Identity;

/// <summary>Creates signed access tokens (JWT); implemented in the API project.</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(AccessTokenRequest request);
}
