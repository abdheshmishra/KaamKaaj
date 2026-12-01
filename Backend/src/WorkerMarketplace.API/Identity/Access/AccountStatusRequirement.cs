using Microsoft.AspNetCore.Authorization;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>
/// Suspended accounts may use only endpoints marked <see cref="AllowWhenSuspendedAttribute"/>; Restricted accounts may
/// not use endpoints marked <see cref="BlockWhenRestrictedAttribute"/>.
/// </summary>
internal sealed class AccountStatusRequirement : IAuthorizationRequirement;
