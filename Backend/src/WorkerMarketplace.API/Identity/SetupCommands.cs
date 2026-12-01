using WorkerMarketplace.Application.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>
/// Command-line tasks run by an operator, not over HTTP:
/// <c>dotnet run --project src/WorkerMarketplace.API -- create-first-admin --name "…" --email "…" --phone "98…"</c>.
/// </summary>
internal static class SetupCommands
{
    public const string CreateFirstAdmin = "create-first-admin";

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        var options = ParseOptions(args.Skip(1).ToArray());
        if (!options.TryGetValue("name", out var name) || !options.TryGetValue("email", out var email)
            || !options.TryGetValue("phone", out var phone))
        {
            await Console.Error.WriteLineAsync(
                "Usage: create-first-admin --name \"Full Name\" --email \"work@email\" --phone \"98XXXXXXXX\"").ConfigureAwait(false);
            return 2;
        }

        using var scope = app.Services.CreateScope();
        var bootstrap = scope.ServiceProvider.GetRequiredService<StaffBootstrap>();
        try
        {
            var result = await bootstrap.CreateFirstAdminAsync(name, email, phone, CancellationToken.None).ConfigureAwait(false);
            // Printed once to the operator's screen only; the database keeps just a hash. Not written to any log.
            Console.WriteLine($"First admin created: {email} (user {result.UserId}).");
            Console.WriteLine();
            Console.WriteLine("Give this set-up token to the admin privately. It works once, until "
                              + $"{result.ExpiresAtUtc:yyyy-MM-dd HH:mm} UTC:");
            Console.WriteLine($"  {result.SetUpToken}");
            Console.WriteLine();
            Console.WriteLine("They choose a password with POST /api/v1/auth/staff/password { token, newPassword }, then sign in with");
            Console.WriteLine("POST /api/v1/auth/staff/login and the code sent to their phone.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            await Console.Error.WriteLineAsync("Not created: " + ex.Message).ConfigureAwait(false);
            return 1;
        }
    }

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                result[args[i][2..]] = args[i + 1];
            }
        }

        return result;
    }
}
