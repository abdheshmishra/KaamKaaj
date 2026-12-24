using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Operations;

/// <summary>
/// The starting reason lists, copied from the design system (section 5.7). English only: an admin adds the Nepali
/// labels. Lists the design system does not fill in yet (quote-reject and others) start empty; the restriction and
/// admin-cancel lists were added in step 10.2.
/// The system-cancel reasons are recorded by timers and never offered as a choice.
/// </summary>
internal static class ReasonCodeSeed
{
    public sealed record Row(string ListCode, string Code, string LabelEn, int SortOrder);

    public static readonly IReadOnlyList<Row> Rows =
    [
        .. List(ReasonLists.CustomerCancel,
            ("changed-my-mind", "Changed my mind"),
            ("found-someone-else", "Found someone else"),
            ("booked-by-mistake", "Booked by mistake"),
            ("wrong-time-or-date", "Wrong time/date"),
            ("provider-asked-to-cancel", "Provider asked me to cancel"),
            ("other", "Other")),
        .. List(ReasonLists.ProviderReject,
            ("not-available", "Not available at that time"),
            ("outside-service-area", "Outside my service area"),
            ("not-in-my-skills", "Job not in my skills"),
            ("price-not-suitable", "Price not suitable"),
            ("other", "Other")),
        .. List(ReasonLists.ProviderCancel,
            ("emergency-or-illness", "Emergency/illness"),
            ("transport-problem", "Transport problem"),
            ("customer-unreachable", "Customer unreachable"),
            ("unsafe-location", "Unsafe location"),
            ("other", "Other")),
        .. List(ReasonLists.ProblemReport,
            ("work-not-completed", "Work not completed"),
            ("poor-quality", "Poor quality"),
            ("charged-more-than-agreed", "Charged more than agreed"),
            ("no-show", "No-show"),
            ("damage-to-property", "Damage to property"),
            ("rude-or-unsafe", "Rude or unsafe behaviour"),
            ("payment-issue", "Payment issue"),
            ("other", "Other")),
        .. List(ReasonLists.ContactSupport,
            ("account-or-login", "Account or login"),
            ("verification", "Verification"),
            ("payments-or-payouts", "Payments/payouts"),
            ("other", "Other")),
        .. List(ReasonLists.KycDecision,
            ("document-unclear", "Document unclear"),
            ("document-expired", "Document expired"),
            ("details-do-not-match", "Name/details don't match"),
            ("selfie-does-not-match", "Selfie doesn't match ID"),
            ("under-18", "Under 18"),
            ("duplicate-account", "Duplicate account"),
            ("other", "Other")),
        .. List(ReasonLists.SystemCancel,
            ("provider-no-response", "The provider did not answer in time"),
            ("company-unassigned-at-slot-start", "No team member was assigned before the start time"),
            ("customer-ended-after-price", "The customer ended the job instead of accepting the price"),
            ("no-new-price", "The provider did not send a new price in time"),
            ("third-price-rejected", "The customer turned down a third price")),
        .. List(ReasonLists.MessageReport,
            ("off-platform-payment", "Asks to pay outside the app"),
            ("abusive-or-rude", "Abusive or rude"),
            ("harassment", "Harassment or threats"),
            ("spam-or-scam", "Spam or scam"),
            ("other", "Other")),

        // Step 10.2 (D-116): reasons staff choose when restricting an account or cancelling a booking.
        .. List(ReasonLists.RestrictionReason,
            ("cash-mismatch-pattern", "Repeated cash mismatches"),
            ("safety-concern", "Safety concern"),
            ("policy-breach", "Breach of platform rules"),
            ("fraud-suspected", "Suspected fraud"),
            ("abusive-behaviour", "Abusive behaviour"),
            ("repeated-no-shows", "Repeated no-shows"),
            ("other", "Other")),
        .. List(ReasonLists.AdminCancel,
            ("customer-not-reachable", "Customer not reachable"),
            ("provider-not-reachable", "Provider not reachable"),
            ("provider-suspended-safety", "Provider suspended for safety"),
            ("customer-suspended-safety", "Customer suspended for safety"),
            ("duplicate-booking", "Duplicate booking"),
            ("asked-by-customer", "Customer asked support to cancel"),
            ("asked-by-provider", "Provider asked support to cancel"),
            ("other", "Other")),

        // Step 10.3 (D-117): why a support agent hands a case to an admin.
        .. List(ReasonLists.SupportEscalation,
            ("needs-refund-decision", "Needs a refund decision"),
            ("needs-manual-completion", "Needs manual completion"),
            ("safety-concern", "Safety concern"),
            ("needs-account-action", "Needs action on an account"),
            ("other", "Other")),

        // Step 10.4 (D-118): why staff hide a review or a provider reply.
        .. List(ReasonLists.ReviewHide,
            ("personal-information", "Contains personal information"),
            ("abusive-language", "Abusive or hateful language"),
            ("fake-or-spam", "Fake or spam"),
            ("not-about-the-job", "Not about the job"),
            ("off-platform-payment", "Asks to pay outside the app"),
            ("other", "Other")),
    ];

    private static IEnumerable<Row> List(string listCode, params (string Code, string LabelEn)[] reasons) =>
        reasons.Select((reason, index) => new Row(listCode, reason.Code, reason.LabelEn, index + 1));
}
