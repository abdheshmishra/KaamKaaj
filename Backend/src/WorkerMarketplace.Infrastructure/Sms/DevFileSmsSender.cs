using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Sms;

/// <summary>SMS settings. Section "Sms". The real Nepal gateway is chosen later (OD-15).</summary>
public sealed class SmsOptions
{
    public const string Section = "Sms";

    /// <summary><c>DevFile</c> (development only) or <c>None</c> (sending fails with 503 until a gateway is added).</summary>
    public string Provider { get; set; } = "None";

    /// <summary>Where DevFile writes messages. Default: %TEMP%\WorkerMarketplace\dev-sms.txt (outside the repository).</summary>
    public string? DevFilePath { get; set; }
}

/// <summary>
/// Development stand-in for a phone: appends each message to a local file outside the repository, so a developer
/// can read the code. It never writes to the application log, and refuses to run outside Development.
/// </summary>
internal sealed class DevFileSmsSender : ISmsSender
{
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private readonly string _path;

    public DevFileSmsSender(IOptions<SmsOptions> options, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("The DevFile SMS sender may only be used in Development.");
        }

        _path = options.Value.DevFilePath is { Length: > 0 } configured
            ? configured
            : Path.Combine(Path.GetTempPath(), "WorkerMarketplace", "dev-sms.txt");
    }

    public async Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z  to {phoneNumberE164}: {message}{Environment.NewLine}");
        await FileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await File.AppendAllTextAsync(_path, line, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            FileLock.Release();
        }
    }
}

/// <summary>No gateway configured: every send fails, so send-otp answers 503 SERVICE_UNAVAILABLE.</summary>
internal sealed class UnconfiguredSmsSender : ISmsSender
{
    public Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No SMS gateway is configured (OD-15).");
}
