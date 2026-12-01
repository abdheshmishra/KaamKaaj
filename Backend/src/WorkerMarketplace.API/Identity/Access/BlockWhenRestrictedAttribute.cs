namespace WorkerMarketplace.API.Identity;

/// <summary>Restricted accounts may not use this endpoint (creating bookings, accepting jobs, quoting).</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class BlockWhenRestrictedAttribute : Attribute;
