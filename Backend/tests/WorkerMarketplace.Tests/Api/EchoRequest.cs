namespace WorkerMarketplace.Tests.Api;

/// <summary>Body accepted and returned unchanged by the test-only echo endpoint.</summary>
public sealed record EchoRequest(string Name, int Quantity);
