using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>
/// Every controller action without <c>[Authorize]</c> or <c>[AllowAnonymous]</c> requires sign-in. Applied to our own
/// actions only, so unknown addresses still answer 404 (not 401).
/// </summary>
internal sealed class RequireSignInByDefault : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        ArgumentNullException.ThrowIfNull(application);
        foreach (var controller in application.Controllers)
        {
            if (DecidesAccess(controller.Attributes))
            {
                continue;
            }

            foreach (var action in controller.Actions.Where(action => !DecidesAccess(action.Attributes)))
            {
                foreach (var selector in action.Selectors)
                {
                    selector.EndpointMetadata.Add(new AuthorizeAttribute());
                }
            }
        }
    }

    private static bool DecidesAccess(IReadOnlyList<object> attributes) =>
        attributes.Any(attribute => attribute is IAuthorizeData or IAllowAnonymous);
}
