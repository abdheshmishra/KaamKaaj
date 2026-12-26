using WorkerMarketplace.Infrastructure;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Settings checked when the server starts anywhere but Development (step 11.6, D-129). <b>Problems</b> stop the start
/// with a list of what to fix: development stand-ins switched on, http or localhost addresses, a missing database
/// connection, the same secret used twice. <b>Warnings</b> are logged and the server starts: parts that are simply
/// not set up yet (SMS company, payment company, virus scanner, …), so the pilot can run with what exists.
/// The secrets themselves (length, presence) are checked by the settings classes (<c>ValidateOnStart</c>).
/// </summary>
public static partial class ProductionSettingsCheck
{
    private static readonly string[] SecretKeys = ["Auth:SigningKey", "Otp:HashKey", "Files:LinkSigningKey"];
    private static readonly string[] WhatsAppKeys = ["WhatsApp:PhoneNumberId", "WhatsApp:AccessToken"];

    public sealed record Result(IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings);

    /// <summary>What must be fixed, and what is only not ready yet. On the trial server
    /// (<paramref name="hostedTest"/>, D-132, D-134) the simple file scanner, messages in a private file and the fixed
    /// sign-in code are warnings, not problems.</summary>
    public static Result Check(IConfiguration configuration, bool hostedTest = false)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var problems = new List<string>();
        var warnings = new List<string>();
        string Value(string key) => configuration[key]?.Trim() ?? "";

        if (Value("ConnectionStrings:WorkerMarketplace").Length == 0)
        {
            problems.Add("ConnectionStrings:WorkerMarketplace is empty: the server has no database.");
        }

        // Development stand-ins. Each of them refuses to work outside Development anyway; saying so here is clearer.
        if (Value("Sms:Provider").Equals("DevFile", StringComparison.OrdinalIgnoreCase))
        {
            (hostedTest ? warnings : problems).Add("Sms:Provider is DevFile (codes written to a file): "
                + (hostedTest ? "keep that file private." : "development only."));
        }

        if (Value("Otp:TestCode").Length > 0)
        {
            (hostedTest ? warnings : problems).Add("Otp:TestCode is set (one sign-in code for everybody): "
                + (hostedTest ? "anyone can sign in as anyone, so no real people's data." : "development only."));
        }

        var whatsApp = Value("WhatsApp:Provider");
        if (whatsApp.Equals("DevFile", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("WhatsApp:Provider is DevFile (codes written to a file): development only.");
        }

        if (whatsApp == "CloudApi")
        {
            foreach (var key in WhatsAppKeys.Where(key => Value(key).Length == 0))
            {
                problems.Add($"{key} is empty: WhatsApp:Provider CloudApi needs it.");
            }
        }

        if (Value("Email:Provider").Equals("DevFile", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("Email:Provider is DevFile (e-mails written to a file): development only.");
        }

        if (Value("Files:Scanner").Equals("DevSignature", StringComparison.OrdinalIgnoreCase))
        {
            const string text = "Files:Scanner is DevSignature (finds only the EICAR test file): ";
            if (hostedTest)
            {
                warnings.Add(text + "no real documents on this server.");
            }
            else
            {
                problems.Add(text + "development only.");
            }
        }

        // Addresses people receive in links, and where the payment company may send them back.
        var adminSite = Value("Staff:AdminSiteUrl");
        if (!IsPublicHttps(adminSite))
        {
            problems.Add($"Staff:AdminSiteUrl must be the admin website's https address (now \"{adminSite}\").");
        }

        var invitationBase = Value("Companies:InvitationLinkBaseUrl");
        if (!IsPublicHttps(invitationBase))
        {
            problems.Add("Companies:InvitationLinkBaseUrl must be the customer website's https address "
                + $"(now \"{invitationBase}\"); invitation SMS links point there.");
        }

        foreach (var prefix in configuration.GetSection("Payments:ReturnUrlPrefixes").GetChildren()
                     .Select(child => child.Value?.Trim() ?? ""))
        {
            var isWebAddress = prefix.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("https:", StringComparison.OrdinalIgnoreCase);
            var isDevAppLink = prefix.StartsWith("exp+", StringComparison.OrdinalIgnoreCase);
            if (isDevAppLink || (isWebAddress && !IsPublicHttps(prefix)))
            {
                problems.Add($"Payments:ReturnUrlPrefixes has \"{prefix}\": only https website addresses and the "
                    + "store apps' links are allowed (no http, localhost or development-app links).");
            }
        }

        // Each secret has one job: one leaked key must not open another door.
        var secrets = SecretKeys
            .Select(key => (Key: key, Value: Value(key)))
            .Where(secret => secret.Value.Length > 0)
            .ToList();
        foreach (var group in secrets.GroupBy(secret => secret.Value, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"{string.Join(" and ", group.Select(secret => secret.Key))} are the same: each needs its own key.");
        }

        // Parts that are not ready yet: the server can start, the gap is logged on every start.
        var codesBySms = Value("Otp:Channel") == "Sms";
        if (Value("Sms:Provider") is "" or "None")
        {
            warnings.Add("Sms:Provider is not set: SMS alerts and invitation texts are not sent"
                + (codesBySms ? ", and nobody can sign in, because Otp:Channel is Sms (OD-15)." : " (OD-15)."));
        }

        if (whatsApp is "" or "None")
        {
            warnings.Add("WhatsApp:Provider is not set: booking messages are not sent"
                + (codesBySms ? "." : ", and nobody can sign in, because codes go by WhatsApp (D-131)."));
        }

        if (Value("Email:Provider") is "" or "None")
        {
            warnings.Add("Email:Provider is not set: staff password links can't be e-mailed (KI-046).");
        }

        if (!hostedTest && Value("Payments:Gateway") is ("" or "TestGateway"))
        {
            warnings.Add("Payments:Gateway is the test company, which works only in Development: online payment is "
                + "unavailable, cash only (OD-03b).");
        }

        if (Value("Files:Scanner") is "" or "None")
        {
            warnings.Add("Files:Scanner is not set: uploaded documents and photos stay waiting for a scan (KI-012).");
        }

        if (Value("Files:LocalRoot").Length == 0)
        {
            warnings.Add("Files:LocalRoot is not set: uploads go to the service account's local application data "
                + "folder; set a folder that the daily backup archives.");
        }

        if (Value("AllowedHosts") is "" or "*")
        {
            warnings.Add("AllowedHosts is \"*\": set it to the API's host name(s).");
        }

        if (!configuration.GetSection("Network:KnownProxies").GetChildren().Any()
            && !configuration.GetSection("Network:KnownNetworks").GetChildren().Any())
        {
            warnings.Add("Network:KnownProxies / KnownNetworks are not set: fine without a reverse proxy; behind one, "
                + "every caller looks like the proxy (shared rate limits, wrong audit addresses).");
        }

        var logsToFile = configuration.GetSection("Serilog:WriteTo").GetChildren()
            .Any(sink => string.Equals(sink["Name"], "File", StringComparison.OrdinalIgnoreCase));
        if (!logsToFile)
        {
            warnings.Add("No Serilog file sink: the health check reads the log files (OPERATIONS.md section 3).");
        }

        return new Result(problems, warnings);
    }

    /// <summary>Runs the check outside Development: logs the warnings and stops the start when there are problems.</summary>
    public static void EnsureSafe(WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (app.Environment.IsDevelopment())
        {
            return;
        }

        var result = Check(app.Configuration, app.Environment.IsHostedTest());
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ProductionSettingsCheck));
        var missingTexts = app.Services.GetRequiredService<Identity.LegalTexts>().Missing();
        var warnings = missingTexts.Count == 0
            ? result.Warnings
            : [.. result.Warnings, LegalTextsMissing(missingTexts)];
        foreach (var warning in warnings)
        {
            Log.NotReady(logger, warning);
        }

        if (result.Problems.Count > 0)
        {
            foreach (var problem in result.Problems)
            {
                Log.Unsafe(logger, problem);
            }

            throw new InvalidOperationException(
                $"The server won't start in {app.Environment.EnvironmentName}: {result.Problems.Count} setting(s) "
                + "must be fixed first:" + Environment.NewLine + "- "
                + string.Join(Environment.NewLine + "- ", result.Problems));
        }
    }

    /// <summary>The help pages say "being prepared" and sign-ups accept a version with no text (KI-013).</summary>
    internal static string LegalTextsMissing(IReadOnlyList<string> documents) =>
        "Legal texts: no English text for the current version of " + string.Join(", ", documents)
        + " in the Legal folder (KI-013).";

    private static bool IsPublicHttps(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && !uri.IsLoopback
        && !uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Warning, Message = "Not ready for real users yet: {Gap}")]
        public static partial void NotReady(ILogger logger, string gap);

        [LoggerMessage(Level = LogLevel.Critical, Message = "Unsafe production setting: {Problem}")]
        public static partial void Unsafe(ILogger logger, string problem);
    }
}
