namespace WorkerMarketplace.Application.Common;

/// <summary>Reason required on sensitive admin actions: text of 10 to 1,000 characters.</summary>
public sealed record ReasonBlock(string? Code, string? Text);
