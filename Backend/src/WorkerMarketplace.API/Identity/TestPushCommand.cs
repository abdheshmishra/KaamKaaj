using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>
/// <c>dotnet run --project src/WorkerMarketplace.API -- send-test-push +9779800000102 [link]</c>: sends one test
/// notification to every phone of that person with push on, through Expo's push service (D-086 step 7.6). The link
/// (for example <c>workermarketplace://work/job/&lt;id&gt;</c>) is opened when the notification is tapped. Development only.
/// </summary>
internal static class TestPushCommand
{
    public const string Name = "send-test-push";

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        if (!app.Environment.IsDevelopment())
        {
            await Console.Error.WriteLineAsync($"Not run: {Name} only works in Development.").ConfigureAwait(false);
            return 1;
        }

        if (args.Length < 2)
        {
            await Console.Error.WriteLineAsync($"Usage: {Name} <phone, e.g. +9779800000102> [link]").ConfigureAwait(false);
            return 1;
        }

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var phone = args[1];
        var userId = await db.Set<User>().Where(u => u.PhoneNumber == phone).Select(u => (long?)u.Id)
            .FirstOrDefaultAsync().ConfigureAwait(false);
        if (userId is null)
        {
            await Console.Error.WriteLineAsync($"No account with phone {phone}.").ConfigureAwait(false);
            return 1;
        }

        var data = new Dictionary<string, string>(StringComparer.Ordinal);
        if (args.Length > 2)
        {
            data["url"] = args[2];
        }

        var result = await scope.ServiceProvider.GetRequiredService<DeviceTokenService>()
            .SendToUserAsync(userId.Value, "Test notification",
                "Push works on this phone. Tap to open the app.", data, null, CancellationToken.None)
            .ConfigureAwait(false);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Accepted by Expo: {result.Accepted}; phones no longer registered (turned off): {result.Gone.Count}; "
            + $"errors: {(result.Errors.Count == 0 ? "none" : string.Join(", ", result.Errors))}."));
        if (result.Accepted == 0 && result.Gone.Count == 0 && result.Errors.Count == 0)
        {
            Console.WriteLine("This person has no phone with notifications on (open the app and allow them first).");
        }

        return result.Errors.Count == 0 ? 0 : 1;
    }
}
