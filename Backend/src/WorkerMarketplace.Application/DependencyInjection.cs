using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using WorkerMarketplace.Application.Development;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Identity.Validators;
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
        services.AddOptions<TermsOptions>().Bind(configuration.GetSection(TermsOptions.Section));
        services.AddOptions<Discovery.DiscoveryOptions>().Bind(configuration.GetSection(Discovery.DiscoveryOptions.Section));
        services.AddOptions<Bookings.BookingOptions>().Bind(configuration.GetSection(Bookings.BookingOptions.Section));
        services.AddOptions<Payments.PaymentOptions>().Bind(configuration.GetSection(Payments.PaymentOptions.SectionName));
        services.AddScoped<Payments.Ledger>();
        services.AddScoped<Payments.BookingCharges>();
        services.AddScoped<Payments.CashPayments>();
        services.AddScoped<Payments.BookingPaymentService>();
        services.AddScoped<Payments.OnlinePaymentService>();
        services.AddScoped<Payments.ProviderMoneyService>();
        services.AddScoped<Payments.PayoutAccountService>();
        services.AddScoped<Payments.RefundService>();
        services.AddScoped<Payments.AdminPaymentService>();
        services.AddScoped<Payments.PayoutMath>();
        services.AddScoped<Payments.PayoutService>();
        services.AddScoped<Payments.PayoutReviewService>();
        services.AddScoped<Payments.ReconciliationService>();
        services.AddScoped<Payments.LedgerCheck>();
        services.AddOptions<Quotes.QuoteOptions>()
            .Bind(configuration.GetSection(Quotes.QuoteOptions.Section));
        services.AddOptions<Notifications.NotificationOptions>()
            .Bind(configuration.GetSection(Notifications.NotificationOptions.Section));
        services.AddOptions<Companies.CompanyOptions>().Bind(configuration.GetSection(Companies.CompanyOptions.Section));
        services.AddOptions<StaffOptions>().Bind(configuration.GetSection(StaffOptions.Section))
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddOptions<Operations.Settings.RuleOptions>()
            .Bind(configuration.GetSection(Operations.Settings.RuleOptions.Section));
        services.AddOptions<Operations.RetentionOptions>()
            .Bind(configuration.GetSection(Operations.RetentionOptions.Section));
        services.AddScoped<Operations.DataRetention>();

        // Admin settings (step 10.5, D-119): saved values override the configured ones for every options class
        // that has settings; readers of IOptions<T>.Value get the current value.
        services.AddSingleton<Operations.Settings.SettingsCache>();
        services.AddScoped<Operations.Settings.SettingsService>();
        services.AddScoped<Operations.AreasAndReasonsService>();
        services.AddScoped<Operations.DashboardService>();
        services.AddScoped<Operations.ReportService>();
        services.AddScoped<Operations.ProductEventRecorder>();
        foreach (var optionsType in Operations.Settings.SettingsCatalog.All.Select(s => s.OptionsType).Distinct())
        {
            services.AddSingleton(typeof(Microsoft.Extensions.Options.IOptions<>).MakeGenericType(optionsType),
                typeof(Operations.Settings.SettingsBackedOptions<>).MakeGenericType(optionsType));
        }

        services.AddValidatorsFromAssemblyContaining<SendOtpRequestValidator>(ServiceLifetime.Singleton);

        services.AddSingleton<Secrets>();
        services.AddScoped<Realtime.BookingParties>();
        services.AddScoped<Chat.ChatService>();
        services.AddScoped<Chat.ChatNotifications>();
        services.AddScoped<Realtime.LiveEvents>();
        services.AddScoped<Notifications.NotificationPlanner>();
        services.AddScoped<Notifications.WhatsAppUpdates>();
        services.AddScoped<Notifications.OutboxProcessor>();
        services.AddScoped<Notifications.NotificationService>();
        services.AddScoped<OtpSender>();
        services.AddScoped<OtpVerifier>();
        services.AddScoped<SessionTokenFactory>();
        services.AddScoped<SignInService>();
        services.AddScoped<SessionService>();
        services.AddScoped<AccountSummaryService>();
        services.AddScoped<AccountActivation>();
        services.AddScoped<TermsAcceptanceService>();
        services.AddScoped<DeviceTokenService>();
        services.AddScoped<Customers.UserProfileService>();
        services.AddScoped<Customers.AddressService>();
        services.AddScoped<StaffSignInService>();
        services.AddScoped<StaffPasswordLinkService>();
        services.AddScoped<StaffLinkMailer>();
        services.AddScoped<StaffAdminService>();
        services.AddScoped<AuditLogQueries>();
        services.AddScoped<Trust.AdminUserQueries>();
        services.AddScoped<Trust.AdminProviderQueries>();
        services.AddScoped<Trust.AccountRestrictionService>();
        services.AddScoped<Trust.AdminBookingService>();
        services.AddScoped<Trust.CaseCore>();
        services.AddScoped<Trust.AdminCaseService>();
        services.AddScoped<Trust.DisputeResolutionService>();
        services.AddScoped<Trust.SupportCaseService>();
        services.AddScoped<Trust.CaseFollowUps>();
        services.AddScoped<Trust.FraudFlagService>();
        services.AddScoped<Trust.FraudRules>();
        services.AddScoped<Trust.ReviewModerationService>();
        services.AddScoped<FirstAdminSetup>();
        services.AddScoped<DevSampleData>();
        services.AddScoped<AuditTrail>();
        services.AddSingleton<Files.FileLinkSigner>();
        services.AddScoped<Files.FileService>();
        services.AddScoped<Catalog.PublicCatalogService>();
        services.AddScoped<Catalog.CategoryAdminService>();
        services.AddScoped<Catalog.ServiceAdminService>();
        services.AddScoped<Catalog.PricingAdminService>();
        services.AddScoped<Catalog.CommissionAdminService>();
        AddProviderServices(services);
        AddCompanyServices(services);
        AddDiscoveryServices(services);
        AddBookingServices(services);

        // ASP.NET Core Identity v3 password hashing (PBKDF2), as specified for Users.PasswordHash.
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        return services;
    }

    /// <summary>Bookings: requests, answers, timers and the lists both sides see.</summary>
    private static void AddBookingServices(IServiceCollection services)
    {
        services.AddScoped<Communication.OutboxWriter>();
        services.AddScoped<Bookings.BookingHistory>();
        services.AddScoped<Bookings.BookingSnapshots>();
        services.AddScoped<Bookings.BookingLookups>();
        services.AddScoped<Bookings.BookingRequestService>();
        services.AddScoped<Bookings.BookingResponseService>();
        services.AddScoped<Bookings.BookingAssignmentService>();
        services.AddScoped<Bookings.BookingCodes>();
        services.AddScoped<Bookings.BookingWorkService>();
        services.AddScoped<Bookings.BookingTimers>();
        services.AddScoped<Bookings.CustomerBookingQueries>();
        services.AddScoped<Bookings.ProviderJobQueries>();
        services.AddScoped<Bookings.BookingTimelineQuery>();
        services.AddScoped<Bookings.VisibleBookings>();
        services.AddScoped<Bookings.BookingCancellationService>();
        services.AddScoped<Bookings.BookingProblemService>();
        services.AddScoped<Trust.ReviewService>();
        services.AddScoped<Trust.ProviderReviewService>();
        services.AddScoped<Trust.CaseService>();

        // Requests for quotes, quotes and inspection offers.
        services.AddScoped<Quotes.QuoteVersions>();
        services.AddScoped<Quotes.JobRequestService>();
        services.AddScoped<Quotes.JobRequestAnswerService>();
        services.AddScoped<Quotes.JobRequestQueries>();
        services.AddScoped<Quotes.BookingQuoteLinks>();
        services.AddScoped<Quotes.BookingQuoteService>();
        services.AddScoped<Quotes.BookingQuoteQuery>();
        services.AddScoped<Quotes.QuoteDecisionService>();
        services.AddScoped<Quotes.QuoteSelectionService>();
        services.AddScoped<Quotes.JobRequestReopener>();
        services.AddScoped<Quotes.JobRequestTimers>();
    }

    /// <summary>Provider sign-up, verification review and provider settings.</summary>
    private static void AddProviderServices(IServiceCollection services)
    {
        services.AddScoped<Providers.ApplicationLookup>();
        services.AddScoped<Providers.ApplicationStepChecker>();
        services.AddScoped<Providers.ApplicationSnapshotReader>();
        services.AddScoped<Providers.ApplicationViewBuilder>();
        services.AddScoped<Providers.ProviderApplicationService>();
        services.AddScoped<Providers.ApplicationStepsService>();
        services.AddScoped<Providers.ApplicationSubmissionService>();
        services.AddScoped<Providers.KycReviewQueueService>();
        services.AddScoped<Providers.KycDetailService>();
        services.AddScoped<Providers.ApprovalEffects>();
        services.AddScoped<Providers.KycDecisionService>();
        services.AddScoped<Providers.ProviderBadgeService>();
        services.AddScoped<Providers.CurrentProviderLookup>();
        services.AddScoped<Providers.ProviderBookability>();
        services.AddScoped<Providers.ProviderProfileService>();
        services.AddScoped<Providers.ProviderOfferingsService>();
        services.AddScoped<Providers.ProviderScheduleService>();
        services.AddScoped<Abstractions.IProviderAccess, Providers.ProviderAccess>();
    }

    /// <summary>Company details, team members and invitations.</summary>
    private static void AddCompanyServices(IServiceCollection services)
    {
        services.AddScoped<Companies.CurrentCompanyLookup>();
        services.AddScoped<Companies.CompanyProfileService>();
        services.AddScoped<Companies.CompanyTeamService>();
        services.AddScoped<Companies.CompanyInvitationService>();
        services.AddScoped<Companies.InvitationAcceptanceService>();
    }

    /// <summary>Provider search, bookable times, public profiles and the area picker.</summary>
    private static void AddDiscoveryServices(IServiceCollection services)
    {
        services.AddScoped<Discovery.BookingRequestChecks>();
        services.AddScoped<Discovery.EligibleProviderFinder>();
        services.AddSingleton<Discovery.BrowseRosterCache>();
        services.AddScoped<Discovery.ProviderSearchService>();
        services.AddScoped<Discovery.ServiceSlotsService>();
        services.AddScoped<Discovery.PublicProviderService>();
        services.AddScoped<Geography.GeoAreasService>();
        services.AddScoped<Geography.AreaImport>();
    }
}
