using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Identity;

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
        services.AddOptions<Files.FilesOptions>().Bind(configuration.GetSection(Files.FilesOptions.Section))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<Providers.ProviderOptions>().Bind(configuration.GetSection(Providers.ProviderOptions.Section));
        services.AddOptions<Providers.TermsOptions>().Bind(configuration.GetSection(Providers.TermsOptions.Section));
        services.AddOptions<StaffOptions>().Bind(configuration.GetSection(StaffOptions.Section))
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddValidatorsFromAssemblyContaining<SendOtpRequestValidator>(ServiceLifetime.Singleton);

        services.AddSingleton<Secrets>();
        services.AddScoped<OtpSender>();
        services.AddScoped<SignInService>();
        services.AddScoped<StaffAccess>();
        services.AddScoped<StaffBootstrap>();
        services.AddScoped<AuditTrail>();
        services.AddScoped<Files.FileService>();
        services.AddScoped<Catalog.PublicCatalog>();
        services.AddScoped<Catalog.CatalogAdmin>();
        services.AddScoped<Catalog.PricingAdmin>();
        services.AddScoped<Providers.ProviderApplications>();
        services.AddScoped<Providers.KycReview>();
        services.AddScoped<Providers.ProviderSettings>();
        services.AddScoped<Abstractions.IProviderAccess, Providers.ProviderAccess>();
        // ASP.NET Core Identity v3 password hashing (PBKDF2), as specified for Users.PasswordHash.
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        return services;
    }
}
