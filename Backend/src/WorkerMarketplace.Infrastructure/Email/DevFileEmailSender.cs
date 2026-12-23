using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Email;

/// <summary>
/// Development stand-in for an inbox: appends each email to a local file outside the repository. It never writes to
/// the application log, and refuses to run outside Development.
/// </summary>
internal sealed class DevFileEmailSender : IEmailSender
{
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private readonly string _path;

    public DevFileEmailSender(IOptions<EmailOptions> options, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("The DevFile email sender may only be used in Development.");
        }

        _path = options.Value.DevFilePath is { Length: > 0 } configured
            ? configured
            : Path.Combine(Path.GetTempPath(), "WorkerMarketplace", "dev-email.txt");
    }

    public async Task SendAsync(string toAddress, string subject, string body, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var text = string.Create(CultureInfo.InvariantCulture,
            $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z  to {toAddress}  subject: {subject}{Environment.NewLine}{body}{Environment.NewLine}---{Environment.NewLine}");

        await FileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await File.AppendAllTextAsync(_path, text, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            FileLock.Release();
        }
    }
}
