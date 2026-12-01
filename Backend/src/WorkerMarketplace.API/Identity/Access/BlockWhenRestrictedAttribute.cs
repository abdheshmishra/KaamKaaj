namespace WorkerMarketplace.API.Identity.Access;

/// <summary>Restricted accounts may not use this endpoint (creating bookings, accepting jobs, quoting).</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class BlockWhenRestrictedAttribute : Attribute;
