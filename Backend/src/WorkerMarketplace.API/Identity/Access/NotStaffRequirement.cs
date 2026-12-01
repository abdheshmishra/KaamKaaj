using Microsoft.AspNetCore.Authorization;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>The user is not a staff member.</summary>
internal sealed class NotStaffRequirement : IAuthorizationRequirement;
