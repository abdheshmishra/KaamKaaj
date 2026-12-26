using Microsoft.Extensions.Configuration;
using WorkerMarketplace.API.Foundation;

namespace WorkerMarketplace.Tests.Unit;

/// <summary>The start-up check outside Development (step 11.6, D-129).</summary>
public sealed class ProductionSettingsCheckTests
{
    // A complete, safe production set-up: nothing to fix, nothing missing.
    private static Dictionary<string, string?> Ready() => new()
    {
        ["ConnectionStrings:WorkerMarketplace"] = "Server=db;Database=WorkerMarketplace;Integrated Security=true",
        ["Auth:SigningKey"] = new string('a', 40),
        ["Otp:HashKey"] = new string('b', 40),
        ["Files:LinkSigningKey"] = new string('c', 40),
        ["Sms:Provider"] = "SomeSmsCompany",
        ["WhatsApp:Provider"] = "CloudApi",
        ["WhatsApp:PhoneNumberId"] = "1001",
        ["WhatsApp:AccessToken"] = "token",
        ["Email:Provider"] = "SomeMailCompany",
        ["Payments:Gateway"] = "Esewa",
        ["Payments:ReturnUrlPrefixes:0"] = "https://www.example.org/",
        ["Payments:ReturnUrlPrefixes:1"] = "workermarketplace://",
        ["Files:Scanner"] = "SomeScanner",
        ["Files:LocalRoot"] = "D:/WorkerMarketplace/files",
        ["Staff:AdminSiteUrl"] = "https://admin.example.org",
        ["Companies:InvitationLinkBaseUrl"] = "https://www.example.org",
        ["AllowedHosts"] = "api.example.org",
        ["Network:KnownProxies:0"] = "10.0.0.5",
        ["Serilog:WriteTo:0:Name"] = "File",
    };

    private static ProductionSettingsCheck.Result Run(Dictionary<string, string?> values) =>
        ProductionSettingsCheck.Check(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

    [Fact]
    public void A_complete_production_setup_passes_without_warnings()
    {
        var result = Run(Ready());

        Assert.Empty(result.Problems);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("Sms:Provider", "DevFile", "Sms:Provider is DevFile")]
    [InlineData("Otp:TestCode", "123456", "Otp:TestCode is set")]
    [InlineData("WhatsApp:Provider", "DevFile", "WhatsApp:Provider is DevFile")]
    [InlineData("WhatsApp:AccessToken", "", "WhatsApp:AccessToken is empty")]
    [InlineData("Email:Provider", "DevFile", "Email:Provider is DevFile")]
    [InlineData("Files:Scanner", "DevSignature", "Files:Scanner is DevSignature")]
    [InlineData("ConnectionStrings:WorkerMarketplace", "", "no database")]
    [InlineData("Staff:AdminSiteUrl", "http://localhost:5174", "Staff:AdminSiteUrl")]
    [InlineData("Staff:AdminSiteUrl", "http://admin.example.org", "Staff:AdminSiteUrl")]
    [InlineData("Staff:AdminSiteUrl", "https://127.0.0.1", "Staff:AdminSiteUrl")]
    [InlineData("Companies:InvitationLinkBaseUrl", "", "Companies:InvitationLinkBaseUrl")]
    [InlineData("Payments:ReturnUrlPrefixes:0", "http://localhost:5173/", "http://localhost:5173/")]
    [InlineData("Payments:ReturnUrlPrefixes:0", "http://www.example.org/", "http://www.example.org/")]
    [InlineData("Payments:ReturnUrlPrefixes:1", "exp+workermarketplace://", "exp+workermarketplace://")]
    public void A_development_or_unsafe_setting_stops_the_start(string key, string value, string expected)
    {
        var values = Ready();
        values[key] = value;

        var result = Run(values);

        Assert.Contains(result.Problems, problem => problem.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void The_trial_server_may_use_the_simple_scanner_a_test_code_and_a_private_message_file()
    {
        var values = Ready();
        values["Files:Scanner"] = "DevSignature";
        values["Otp:TestCode"] = "123456";
        values["Sms:Provider"] = "DevFile";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var trial = ProductionSettingsCheck.Check(configuration, hostedTest: true);
        Assert.Empty(trial.Problems);
        Assert.Contains(trial.Warnings, warning => warning.Contains("anyone can sign in as anyone", StringComparison.Ordinal));
        Assert.Equal(3, ProductionSettingsCheck.Check(configuration).Problems.Count);

        values["WhatsApp:Provider"] = "DevFile";
        configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.Single(ProductionSettingsCheck.Check(configuration, hostedTest: true).Problems);
    }

    [Fact]
    public void The_same_secret_used_for_two_jobs_stops_the_start()
    {
        var values = Ready();
        values["Otp:HashKey"] = values["Auth:SigningKey"];

        var problem = Assert.Single(Run(values).Problems);

        Assert.Contains("Auth:SigningKey and Otp:HashKey are the same", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Parts_not_set_up_yet_are_warnings_and_the_server_still_starts()
    {
        var values = Ready();
        foreach (var key in new[] { "Sms:Provider", "WhatsApp:Provider", "Email:Provider", "Payments:Gateway", "Files:Scanner", "Files:LocalRoot",
                     "AllowedHosts", "Network:KnownProxies:0", "Serilog:WriteTo:0:Name" })
        {
            values.Remove(key);
        }

        var result = Run(values);

        Assert.Empty(result.Problems);
        Assert.Equal(9, result.Warnings.Count);
        Assert.Contains(result.Warnings, warning => warning.StartsWith("Sms:Provider is not set", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, warning => warning.Contains("cash only", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, warning => warning.Contains("nobody can sign in, because codes go by WhatsApp", StringComparison.Ordinal));
    }
}
