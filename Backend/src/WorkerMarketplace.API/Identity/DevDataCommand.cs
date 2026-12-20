using WorkerMarketplace.Application.Development;

namespace WorkerMarketplace.API.Identity;

/// <summary>
/// <c>dotnet run --project src/WorkerMarketplace.API -- seed-dev-data</c>: fills the development database with clearly
/// fake areas, services and workers so the web app can be tried by hand (D-067). Refuses outside Development.
/// </summary>
internal static class DevDataCommand
{
    public const string Name = "seed-dev-data";

    public static async Task<int> RunAsync(WebApplication app)
    {
        if (!CanRunIn(app.Environment))
        {
            await Console.Error.WriteLineAsync(
                    $"Not run: {Name} only works when ASPNETCORE_ENVIRONMENT is Development "
                    + $"(this is {app.Environment.EnvironmentName}).")
                .ConfigureAwait(false);
            return 1;
        }

        using var scope = app.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<DevSampleData>()
            .SeedAsync(CancellationToken.None).ConfigureAwait(false);

        Console.WriteLine(result.AlreadyPresent
            ? result.RolesAdded > 0
                ? $"Sample data is already there; gave {result.RolesAdded} sample workers their worker role."
                : "Sample data is already there; nothing changed."
            : $"Sample data added: {result.Wards} wards in Sample Metro, {result.Services} services, "
              + $"{result.Workers} approved sample workers.");
        if (result.CompanyAdded)
        {
            Console.WriteLine("Added the sample company: admin +9779800000111, members +9779800000112 and "
                + "+9779800000113 (ID not checked yet).");
        }

        return 0;
    }

    /// <summary>Only a developer's own machine. Staging and production never get sample data.</summary>
    public static bool CanRunIn(IHostEnvironment environment) => environment.IsDevelopment();
}
