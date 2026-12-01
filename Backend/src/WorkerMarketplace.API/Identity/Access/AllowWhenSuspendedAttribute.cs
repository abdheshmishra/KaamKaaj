namespace WorkerMarketplace.API.Identity.Access;

/// <summary>
/// The endpoint stays usable for Suspended accounts (viewing the notice, paying outstanding amounts, contacting
/// support).
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowWhenSuspendedAttribute : Attribute;
