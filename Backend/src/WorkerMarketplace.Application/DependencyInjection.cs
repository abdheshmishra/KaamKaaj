using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Identity;

namespace WorkerMarketplace.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Settings are checked when the app starts: a missing secret stops startup with a clear message.
        services.AddOptions<OtpOptions>().Bind(configuration.GetSection(OtpOptions.Section))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<AuthOptions>().Bind(configuration.GetSection(AuthOptions.Section))
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddValidatorsFromAssemblyContaining<SendOtpRequestValidator>(ServiceLifetime.Singleton);

        services.AddSingleton<Secrets>();
        services.AddScoped<OtpSender>();
        services.AddScoped<SignInService>();
        return services;
    }
}
