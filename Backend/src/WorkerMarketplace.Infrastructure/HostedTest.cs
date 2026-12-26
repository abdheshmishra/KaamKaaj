using Microsoft.Extensions.Hosting;

namespace WorkerMarketplace.Infrastructure;

/// <summary>
/// The owner's trial server on the internet (D-132): <c>ASPNETCORE_ENVIRONMENT=HostedTest</c>. As strict as production
/// except for three stand-ins nobody should wait for: the fake payment company, the simple file scanner, and a sample
/// catalog without sample people. Never real customers, documents or money.
/// </summary>
public static class HostedTest
{
    public const string EnvironmentName = "HostedTest";

    public static bool IsHostedTest(this IHostEnvironment environment) => environment.IsEnvironment(EnvironmentName);
}
