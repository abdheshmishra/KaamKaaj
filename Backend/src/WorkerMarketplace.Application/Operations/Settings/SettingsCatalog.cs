using System.Globalization;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Operations.Settings;

/// <summary>
/// One setting an admin can change: where it lives (an options class and property), its range and unit. The value in
/// <c>ops.SystemSettings</c>, when there is one, overrides the configured default.
/// </summary>
public sealed record SettingDefinition(
    string Key,
    string Group,
    Type OptionsType,
    string Property,
    int Min,
    int Max,
    string Unit,
    string Description)
{
    public string ValueType { get; init; } = SettingValueTypes.Whole;

    internal int Read(object options) =>
        (int)OptionsType.GetProperty(Property)!.GetValue(options)!;

    internal void Write(object options, string value) =>
        OptionsType.GetProperty(Property)!.SetValue(options, int.Parse(value, CultureInfo.InvariantCulture));
}

/// <summary>A setting shown but not changeable here (decided elsewhere, or fixed in this version).</summary>
public sealed record ReadOnlySetting(string Key, string Value);

/// <summary>
/// Every changeable setting (FR-ADM-012, UX-37, SCHEMA_TABLES §11). Grouped as the settings page shows them; each
/// group is saved on its own. Values are whole numbers.
/// </summary>
public static class SettingsCatalog
{
    public static readonly IReadOnlyList<SettingDefinition> All =
    [
        new("booking.response-window.same-day-minutes", "booking", typeof(DiscoveryOptions), nameof(DiscoveryOptions.SameDayResponseMinutes), 5, 240, "minutes", "How long a provider has to answer a request for today."),
        new("booking.response-window.scheduled-minutes", "booking", typeof(DiscoveryOptions), nameof(DiscoveryOptions.ScheduledResponseMinutes), 30, 1440, "minutes", "How long a provider has to answer a request for a later day."),
        new("company.assign-before-slot-minutes", "booking", typeof(BookingOptions), nameof(BookingOptions.AssignBeforeSlotMinutes), 30, 720, "minutes", "A company must assign a team member this long before the start."),
        new("booking.max-quantity-hours", "booking", typeof(DiscoveryOptions), nameof(DiscoveryOptions.MaxQuantityHours), 1, 24, "hours", "Most hours a customer can book for an hourly service."),
        new("completion.followup-hours", "booking", typeof(RuleOptions), nameof(RuleOptions.CompletionFollowUpHours), 12, 168, "hours", "Handed-in work waits this long for the customer before support follows up and an admin may complete it."),

        new("jobrequest.expiry-days", "quotes", typeof(QuoteOptions), nameof(QuoteOptions.JobRequestExpiryDays), 1, 30, "days", "A request for quotes closes after this many days."),
        new("jobrequest.max-recipients", "quotes", typeof(QuoteOptions), nameof(QuoteOptions.MaxRecipients), 1, 10, "providers", "Most providers one request for quotes can go to."),
        new("quote.validity-default-days", "quotes", typeof(QuoteOptions), nameof(QuoteOptions.ValidityDefaultDays), 1, 30, "days", "A quote is valid this long unless the provider chooses otherwise."),
        new("quote.validity-max-days", "quotes", typeof(QuoteOptions), nameof(QuoteOptions.ValidityMaxDays), 1, 90, "days", "Longest a provider can keep a quote valid."),
        new("quote.max-lines", "quotes", typeof(QuoteOptions), nameof(QuoteOptions.MaxLines), 1, 100, "lines", "Most lines on one quote."),
        new("quote.new-price-hours", "quotes", typeof(QuoteOptions), nameof(QuoteOptions.NewPriceHours), 1, 72, "hours", "How long a provider has to send a new price after one is turned down."),

        new("otp.expiry-seconds", "sign-in", typeof(OtpOptions), nameof(OtpOptions.ExpirySeconds), 60, 900, "seconds", "How long a sign-in code works."),
        new("otp.max-attempts", "sign-in", typeof(OtpOptions), nameof(OtpOptions.MaxAttempts), 3, 10, "attempts", "Wrong tries before a sign-in code stops working."),
        new("otp.resend-cooldown-seconds", "sign-in", typeof(OtpOptions), nameof(OtpOptions.ResendCooldownSeconds), 30, 300, "seconds", "Wait before another code can be sent."),
        new("otp.max-per-phone-per-hour", "sign-in", typeof(OtpOptions), nameof(OtpOptions.MaxPerPhonePerHour), 3, 20, "codes", "Most codes one phone number can get in an hour."),

        new("staff.lockout-failures", "staff", typeof(StaffOptions), nameof(StaffOptions.LockoutFailures), 3, 10, "attempts", "Wrong staff passwords before the account is locked."),
        new("staff.lockout-minutes", "staff", typeof(StaffOptions), nameof(StaffOptions.LockoutMinutes), 5, 120, "minutes", "How long a staff account stays locked."),
        new("staff.password-link-hours", "staff", typeof(StaffOptions), nameof(StaffOptions.PasswordLinkHours), 1, 72, "hours", "How long a staff set-up or reset link works."),
        new("staff.password-min-length", "staff", typeof(StaffOptions), nameof(StaffOptions.PasswordMinLength), 12, 64, "characters", "Shortest staff password."),

        new("provider.reapply-days", "providers", typeof(ProviderOptions), nameof(ProviderOptions.ReapplyDays), 1, 365, "days", "Wait before a rejected applicant can apply again."),
        new("invitation.expiry-days", "providers", typeof(CompanyOptions), nameof(CompanyOptions.InvitationExpiryDays), 1, 30, "days", "How long a company invitation works."),
        new("search.new-provider-review-threshold", "providers", typeof(DiscoveryOptions), nameof(DiscoveryOptions.NewProviderReviewThreshold), 1, 20, "reviews", "Reviews a provider needs before a rating is shown instead of \"New\"."),
        new("search.new-provider-slots-in-top5", "providers", typeof(DiscoveryOptions), nameof(DiscoveryOptions.NewProviderSlotsInTop5), 0, 5, "places", "Places kept for new providers in the first five results."),
        new("upload.public-link-hours", "providers", typeof(FilesOptions), nameof(FilesOptions.PublicLinkHours), 1, 168, "hours", "How long a link to a public photo works."),

        new("fraud.customer-cancel-limit", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudCustomerCancelLimit), 2, 20, "bookings", "Customer cancellations that raise a flag."),
        new("fraud.customer-cancel-days", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudCustomerCancelDays), 1, 90, "days", "…counted over this many days."),
        new("fraud.provider-cancel-limit", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudProviderCancelLimit), 2, 20, "bookings", "Provider cancellations that raise a flag."),
        new("fraud.provider-cancel-days", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudProviderCancelDays), 1, 90, "days", "…counted over this many days."),
        new("fraud.cash-mismatch-limit", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudCashMismatchLimit), 1, 20, "mismatches", "Cash mismatches on one provider's jobs that raise a flag."),
        new("fraud.cash-mismatch-days", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudCashMismatchDays), 1, 90, "days", "…counted over this many days."),
        new("fraud.otp-failure-limit", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudOtpFailureLimit), 5, 100, "codes", "Wrong sign-in codes for one account that raise a flag."),
        new("fraud.otp-failure-hours", "trust", typeof(RuleOptions), nameof(RuleOptions.FraudOtpFailureHours), 1, 168, "hours", "…counted over this many hours."),

        new("retention.unattached-upload-days", "retention", typeof(RetentionOptions), nameof(RetentionOptions.UnattachedUploadDays), 0, 30, "days", "Uploads never attached to anything (or replaced since) are removed after this many days. 0 keeps them."),
        new("retention.idempotency-record-days", "retention", typeof(RetentionOptions), nameof(RetentionOptions.IdempotencyRecordDays), 0, 90, "days", "Saved answers to repeated requests are removed this many days after they stop being used. 0 keeps them."),
        new("retention.rejected-application-document-days", "retention", typeof(RetentionOptions), nameof(RetentionOptions.RejectedApplicationDocumentDays), 0, 3650, "days", "Identity and business documents of a rejected application are removed this many days after the decision. 0 keeps them (OD-09)."),
        new("retention.booking-photo-days", "retention", typeof(RetentionOptions), nameof(RetentionOptions.BookingPhotoDays), 0, 3650, "days", "Booking, work and chat photos are removed this many days after the booking ended, never while a case is open. 0 keeps them (OD-09)."),
    ];

    public static readonly IReadOnlyList<string> Groups = [.. All.Select(s => s.Group).Distinct()];

    /// <summary>Shown on the page; fixed in this version or decided outside the app.</summary>
    public static readonly IReadOnlyList<ReadOnlySetting> ReadOnly =
    [
        new("review.window-days", "14"),
        new("dispute.window-days", "7"),
        new("chat.after-completion-days", "7"),
        new("noshow.grace-minutes", "30"),
        new("payout.weekday", "Friday (period Friday–Thursday)"),
        new("support.hours", "09:00–18:00 daily"),
        new("retention.other", "Chat text, case evidence, payments and the audit log are kept (OD-09)"),
        new("whatsapp.messages", "Sign-in codes; booking made, accepted and work finished (customer, provider, admins)"),
        new("sms.gateway", "Depends on OD-15"),
        new("payments.online-provider", "Depends on OD-03b"),
    ];

    private static readonly Dictionary<string, SettingDefinition> ByKey = All.ToDictionary(s => s.Key, StringComparer.Ordinal);

    public static SettingDefinition? Find(string key) => ByKey.GetValueOrDefault(key);

    public static IEnumerable<SettingDefinition> For(Type optionsType) => All.Where(s => s.OptionsType == optionsType);
}
