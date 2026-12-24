using WorkerMarketplace.Application.Geography;

namespace WorkerMarketplace.API.Discovery;

/// <summary>
/// <c>dotnet WorkerMarketplace.API.dll import-areas --file areas.csv [--check]</c>: loads the ward list from the owner's
/// area file (KI-009, D-130). <c>--check</c> reads the file and says what would change without saving. Works in every
/// environment, because the real server needs it too. New wards start switched off.
/// </summary>
internal static class AreaImportCommand
{
    public const string Name = "import-areas";

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        var fileAt = Array.IndexOf(args, "--file");
        if (fileAt < 0 || fileAt + 1 >= args.Length)
        {
            await Console.Error.WriteLineAsync($"Usage: {Name} --file <areas.csv> [--check]").ConfigureAwait(false);
            return 2;
        }

        var path = args[fileAt + 1];
        if (!File.Exists(path))
        {
            await Console.Error.WriteLineAsync($"Not found: {path}").ConfigureAwait(false);
            return 2;
        }

        IReadOnlyList<AreaRow> rows;
        try
        {
            rows = AreaImport.Parse(await File.ReadAllLinesAsync(path).ConfigureAwait(false));
        }
        catch (FormatException error)
        {
            await Console.Error.WriteLineAsync(error.Message).ConfigureAwait(false);
            return 1;
        }

        var save = !args.Contains("--check");
        using var scope = app.Services.CreateScope();
        AreaImportResult result;
        try
        {
            result = await scope.ServiceProvider.GetRequiredService<AreaImport>()
                .ImportAsync(rows, save, CancellationToken.None).ConfigureAwait(false);
        }
        catch (FormatException error)
        {
            await Console.Error.WriteLineAsync(error.Message).ConfigureAwait(false);
            return 1;
        }

        Console.WriteLine($"{(result.Saved ? "Loaded" : "Checked (nothing saved)")}: {rows.Count} municipalities in the file. "
            + $"Added {result.ProvincesAdded} provinces, {result.DistrictsAdded} districts, "
            + $"{result.MunicipalitiesAdded} municipalities, {result.WardsAdded} wards (switched off); "
            + $"corrected {result.NamesUpdated} names.");
        if (result.Saved && result.WardsAdded > 0)
        {
            Console.WriteLine("Switch the pilot wards on in the admin website: Settings → Areas.");
        }

        return 0;
    }
}
