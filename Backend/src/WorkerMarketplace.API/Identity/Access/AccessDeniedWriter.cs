using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>
/// 403 answers as Problem Details with the most useful code: ACCOUNT_SUSPENDED, ACCOUNT_RESTRICTED, FORBIDDEN (wrong
/// role / permission) or PROVIDER_NOT_APPROVED. 401 answers are written by the token check.
/// </summary>
internal sealed class AccessDeniedWriter(IProblemDetailsService problems) : IAuthorizationMiddlewareResultHandler
{
    private static readonly string[] Priority =
    [
        ErrorCodes.AccountSuspended,
        ErrorCodes.AccountRestricted,
        ErrorCodes.Forbidden,
        ErrorCodes.ProviderNotApproved,
    ];

    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);
        if (!authorizeResult.Forbidden)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);
            return;
        }

        var reasons = authorizeResult.AuthorizationFailure?.FailureReasons
            .Select(reason => reason.Message)
            .ToHashSet() ?? [];
        var code = Priority.FirstOrDefault(reasons.Contains) ?? ErrorCodes.Forbidden;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = TitleFor(code),
        };
        problem.Extensions["code"] = code;
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        var problemContext = new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem };
        await problems.WriteAsync(problemContext).ConfigureAwait(false);
    }

    private static string TitleFor(string code) => code switch
    {
        ErrorCodes.AccountSuspended =>
            "Your account is suspended. You can view the notice, pay outstanding amounts and contact support.",
        ErrorCodes.AccountRestricted => "Your account is restricted, so this action isn't available.",
        ErrorCodes.ProviderNotApproved => "Your provider account isn't approved yet.",
        _ => "You don't have access to this.",
    };
}
