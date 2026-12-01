using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace WorkerMarketplace.Tests.Api;

/// <summary>
/// Starts the real API in memory. The database points at a closed local port, so tests never touch a real
/// database and the readiness check is expected to report Unhealthy. Test-only endpoints live in
/// <see cref="TestOnlyController"/>.
/// </summary>
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    public const string UnreachableDatabase =
        "Data Source=127.0.0.1,1;Initial Catalog=Nothing;Integrated Security=false;User Id=x;Password=x;Connect Timeout=1;Encrypt=False";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:WorkerMarketplace"] = UnreachableDatabase,
            ["Auth:SigningKey"] = TestKeys.SigningKey,
            ["Otp:HashKey"] = TestKeys.OtpHashKey,
            ["Files:LinkSigningKey"] = TestKeys.FileLinkKey,
        }));
        builder.ConfigureServices(services =>
            services.AddControllers().AddApplicationPart(typeof(TestOnlyController).Assembly));
    }
}

/// <summary>Throwaway keys used only by tests.</summary>
public static class TestKeys
{
    public const string SigningKey = "test-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz";
    public const string OtpHashKey = "test-otp-hash-key-0123456789-abcdefghijklmnopqrstuvwxyz";
    public const string FileLinkKey = "test-file-link-key-0123456789-abcdefghijklmnopqrstuvwxyz";
}
