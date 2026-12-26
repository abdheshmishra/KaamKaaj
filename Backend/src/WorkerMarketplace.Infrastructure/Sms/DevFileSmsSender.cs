using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Sms;

/// <summary>
/// Development stand-in for a phone: appends each message to a local file outside the repository, so a developer
/// can read the code. It never writes to the application log, and refuses to run outside Development and the trial
/// server (D-134), where the file lies outside the website's public folder.
/// </summary>
internal sealed class DevFileSmsSender : ISmsSender
{
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private readonly string _path;

    public DevFileSmsSender(IOptions<SmsOptions> options, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment() && !environment.IsHostedTest())
        {
            throw new InvalidOperationException("The DevFile SMS sender may only be used in Development and on the trial server.");
        }

        _path = options.Value.DevFilePath is { Length: > 0 } configured
            ? Path.GetFullPath(configured, environment.ContentRootPath)
            : Path.Combine(Path.GetTempPath(), "WorkerMarketplace", "dev-sms.txt");
    }

    public async Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z  to {phoneNumberE164}: {message}{Environment.NewLine}");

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
