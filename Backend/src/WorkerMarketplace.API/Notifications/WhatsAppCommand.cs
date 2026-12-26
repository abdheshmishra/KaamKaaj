using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Infrastructure.WhatsApp;

namespace WorkerMarketplace.API.Notifications;

/// <summary>
/// <c>dotnet run --project src/WorkerMarketplace.API -- whatsapp …</c> (D-131), to set WhatsApp up with Meta:
/// <c>texts</c> shows the message texts; <c>create-templates</c> sends them to Meta for approval; <c>status</c> shows
/// what Meta says; <c>number</c> shows the number we send from; <c>register</c> connects our own number (asks for a PIN
/// on standard input); <c>test-code 98…</c> and <c>test-message 98…</c> send a sample. Works in every environment.
/// </summary>
internal static class WhatsAppCommand
{
    public const string Name = "whatsapp";

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var action = args.Length > 1 ? args[1] : "";
        if (action == "texts")
        {
            foreach (var template in WhatsAppTemplates.Updates)
            {
                Console.WriteLine($"{template.Name}\n  {template.Body}\n  e.g. {template.Fill(template.Samples)}\n");
            }

            Console.WriteLine($"{WhatsAppTemplates.CodeTemplateName}\n  Sign-in code; Meta writes this text itself.");
            return 0;
        }

        try
        {
            switch (action)
            {
                case "create-templates":
                    Require(services);
                    var results = await services.GetRequiredService<WhatsAppCloudApi>()
                        .CreateTemplatesAsync(services.GetRequiredService<IOptions<OtpOptions>>().Value.ExpirySeconds / 60, default)
                        .ConfigureAwait(false);
                    foreach (var (name, ok, result) in results)
                    {
                        Console.WriteLine($"{(ok ? "OK    " : "FAILED")} {name}: {result}");
                    }

                    return results.All(r => r.Ok) ? 0 : 1;
                case "status":
                    Require(services);
                    foreach (var line in await services.GetRequiredService<WhatsAppCloudApi>().TemplateStatusAsync(default)
                                 .ConfigureAwait(false))
                    {
                        Console.WriteLine(line);
                    }

                    return 0;
                case "number":
                    Require(services);
                    foreach (var line in await services.GetRequiredService<WhatsAppCloudApi>().NumberStatusAsync(default)
                                 .ConfigureAwait(false))
                    {
                        Console.WriteLine(line);
                    }

                    return 0;
                case "register":
                    Require(services);
                    var pin = (await Console.In.ReadLineAsync().ConfigureAwait(false))?.Trim() ?? "";
                    if (pin.Length != 6 || !pin.All(char.IsAsciiDigit))
                    {
                        throw new InvalidOperationException("The PIN must be 6 digits. Nothing was sent.");
                    }

                    await services.GetRequiredService<WhatsAppCloudApi>().RegisterNumberAsync(pin, default).ConfigureAwait(false);
                    Console.WriteLine("Registered. Messages can now be sent from this number.");
                    return 0;
                case "test-code" or "test-message" when args.Length > 2 && PhoneNumber.TryNormalise(args[2], out var phone):
                    var sender = services.GetRequiredService<IWhatsAppSender>();
                    if (action == "test-code")
                    {
                        await sender.SendCodeAsync(phone, "123456", 5, default).ConfigureAwait(false);
                    }
                    else
                    {
                        var sample = WhatsAppTemplates.For(WhatsAppTemplates.Accepted, WhatsAppAudience.Customer);
                        await sender.SendUpdateAsync(phone,
                            new WhatsAppMessage(sample.Name, sample.Samples, sample.Fill(sample.Samples)), default)
                            .ConfigureAwait(false);
                    }

                    Console.WriteLine("Accepted. It should arrive on that phone in a few seconds.");
                    return 0;
                default:
                    await Console.Error.WriteLineAsync(
                        $"Usage: {Name} texts | create-templates | status | number | register | test-code <phone> | test-message <phone>")
                        .ConfigureAwait(false);
                    return 2;
            }
        }
        catch (Exception error) when (error is HttpRequestException or WhatsAppUndeliverableException or InvalidOperationException)
        {
            await Console.Error.WriteLineAsync(error.Message).ConfigureAwait(false);
            return 1;
        }
    }

    private static void Require(IServiceProvider services)
    {
        var settings = services.GetRequiredService<IOptions<WhatsAppOptions>>().Value;
        if (settings.AccessToken.Length == 0 || settings.BusinessAccountId.Length == 0)
        {
            throw new InvalidOperationException("Set WhatsApp:AccessToken and WhatsApp:BusinessAccountId first (WHATSAPP_SETUP.md).");
        }
    }
}
