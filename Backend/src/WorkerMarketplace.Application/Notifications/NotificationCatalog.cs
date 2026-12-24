namespace WorkerMarketplace.Application.Notifications;

/// <summary>Who hears about an event.</summary>
internal enum Recipients
{
    /// <summary>The booking's or quote request's customer.</summary>
    Customer,

    /// <summary>The individual worker, or a company's admins and the member who has the job.</summary>
    ProviderSide,

    /// <summary>The individual worker, or a company's admins (members only hear about jobs they have).</summary>
    ProviderAdmins,

    /// <summary>The member who has just been given the job.</summary>
    NewMember,

    /// <summary>The member the job was taken from.</summary>
    PreviousMember,

    /// <summary>Every provider a quote request was sent to.</summary>
    RequestProviders,

    /// <summary>The other side of a booking from the person who opened a case.</summary>
    CaseOtherParty,

    /// <summary>The person who opened a case and the other side of its booking.</summary>
    CaseParties,
}

/// <summary>The screen a notification opens.</summary>
internal enum LinkTarget
{
    Booking,
    BookingCheck,
    BookingReview,
    BookingQuotes,
    Job,
    CustomerRequest,
    ProviderRequest,
    Case,
    ProviderReviews,
    BookingChat,
    JobChat,
}

/// <summary>
/// A notification's texts. {name} is the other person (first name, or the company name), {service} the service and
/// {case} the case number — nothing else, so they are safe on a lock screen (DESIGN_SYSTEM §5.5).
/// </summary>
internal sealed record NotificationText(string TitleEn, string BodyEn, string TitleNe, string BodyNe);

internal sealed record Audience(Recipients Who, NotificationText Text, LinkTarget Link, string? Type = null);

/// <param name="Type">The notification type shown to the apps (API §10 list).</param>
/// <param name="Audiences">Who hears about it, each with their own text and link.</param>
internal sealed record EventRule(string Type, IReadOnlyList<Audience> Audiences);

/// <summary>
/// What each outbox event means for people (API §10). Events not listed here (the status marks of price steps and
/// problem reports, whose own events carry the news) make no notification.
/// </summary>
internal static class NotificationCatalog
{
    private static readonly Dictionary<string, EventRule> Rules = new(StringComparer.Ordinal)
    {
        ["booking.requested"] = Rule("booking.requested",
            new Audience(Recipients.ProviderAdmins, new("New booking request", "{name} asked for {service}.",
                "नयाँ बुकिङ अनुरोध", "{name} ले {service} माग्नुभयो।"), LinkTarget.Job)),
        ["booking.accepted"] = Rule("booking.accepted",
            new Audience(Recipients.Customer, new("Booking accepted", "{name} accepted your {service} booking.",
                "बुकिङ स्वीकार भयो", "{name} ले तपाईंको {service} बुकिङ स्वीकार गर्नुभयो।"), LinkTarget.Booking)),
        ["booking.rejected"] = Rule("booking.rejected",
            new Audience(Recipients.Customer, new("Booking not accepted",
                "{name} can't take your {service} booking. You can choose another provider.",
                "बुकिङ स्वीकार भएन", "{name} ले तपाईंको {service} बुकिङ लिन सक्नुभएन। अर्को सेवा प्रदायक छान्न सक्नुहुन्छ।"),
                LinkTarget.Booking)),
        ["booking.expired"] = Rule("booking.expired",
            new Audience(Recipients.Customer, new("No answer in time",
                "Your {service} request wasn't answered in time. You can choose another provider.",
                "समयमा जवाफ आएन", "तपाईंको {service} अनुरोधको समयमा जवाफ आएन। अर्को सेवा प्रदायक छान्न सक्नुहुन्छ।"),
                LinkTarget.Booking),
            new Audience(Recipients.ProviderAdmins, new("Request expired", "The {service} request from {name} has expired.",
                "अनुरोधको समय सकियो", "{name} को {service} अनुरोधको समय सकियो।"), LinkTarget.Job)),
        ["booking.cancelled"] = Rule("booking.cancelled",
            new Audience(Recipients.Customer, new("Booking cancelled", "Your {service} booking was cancelled.",
                "बुकिङ रद्द भयो", "तपाईंको {service} बुकिङ रद्द भयो।"), LinkTarget.Booking),
            new Audience(Recipients.ProviderSide, new("Job cancelled", "The {service} job for {name} was cancelled.",
                "काम रद्द भयो", "{name} को {service} काम रद्द भयो।"), LinkTarget.Job)),
        ["booking.member-assigned"] = Rule("booking.member-assigned",
            new Audience(Recipients.Customer, new("Worker chosen", "{name} will do your {service} job.",
                "कामदार छानियो", "{name} ले तपाईंको {service} काम गर्नुहुनेछ।"), LinkTarget.Booking),
            new Audience(Recipients.NewMember, new("New job for you", "You have a {service} job for {name}.",
                "तपाईंलाई नयाँ काम", "तपाईंलाई {name} को {service} काम दिइयो।"), LinkTarget.Job,
                "booking.assigned-to-you"),
            new Audience(Recipients.PreviousMember, new("Job moved", "The {service} job for {name} was given to someone else.",
                "काम सारियो", "{name} को {service} काम अरू कसैलाई दिइयो।"), LinkTarget.Job,
                "booking.reassigned-away")),
        ["booking.en-route"] = Rule("booking.en-route",
            new Audience(Recipients.Customer, new("On the way", "{name} is on the way for your {service} booking.",
                "बाटोमा हुनुहुन्छ", "{name} तपाईंको {service} बुकिङका लागि बाटोमा हुनुहुन्छ।"), LinkTarget.Booking)),
        ["booking.arrived"] = Rule("booking.arrived",
            new Audience(Recipients.Customer, new("Arrived", "{name} has arrived for your {service} booking.",
                "आइपुग्नुभयो", "{name} तपाईंको {service} बुकिङका लागि आइपुग्नुभयो।"), LinkTarget.Booking)),
        ["booking.inspecting"] = Rule("booking.inspecting",
            new Audience(Recipients.Customer, new("Inspection started", "{name} has started the inspection for {service}.",
                "जाँच सुरु भयो", "{name} ले {service} को जाँच सुरु गर्नुभयो।"), LinkTarget.Booking)),
        ["booking.in-progress"] = Rule("booking.in-progress",
            new Audience(Recipients.Customer, new("Work started", "{name} has started work on your {service} booking.",
                "काम सुरु भयो", "{name} ले तपाईंको {service} बुकिङको काम सुरु गर्नुभयो।"), LinkTarget.Booking)),
        ["booking.work-submitted"] = Rule("booking.work-submitted",
            new Audience(Recipients.Customer, new("Please check the work",
                "{name} has finished your {service} job. Check it and confirm.",
                "कृपया काम जाँच्नुहोस्", "{name} ले तपाईंको {service} काम सक्नुभयो। जाँचेर पुष्टि गर्नुहोस्।"),
                LinkTarget.BookingCheck)),
        ["booking.completed"] = Rule("booking.completed",
            new Audience(Recipients.Customer, new("Booking completed",
                "Your {service} booking is complete. Tell others how it went.",
                "बुकिङ सम्पन्न भयो", "तपाईंको {service} बुकिङ सम्पन्न भयो। कस्तो भयो, अरूलाई बताउनुहोस्।"),
                LinkTarget.BookingReview),
            new Audience(Recipients.ProviderSide, new("Job completed", "The {service} job for {name} is complete.",
                "काम सम्पन्न भयो", "{name} को {service} काम सम्पन्न भयो।"), LinkTarget.Job)),
        ["booking.disputed"] = Rule("booking.disputed",
            new Audience(Recipients.ProviderSide, new("Problem reported",
                "{name} reported a problem with the {service} job. Support will be in touch.",
                "समस्या रिपोर्ट गरियो", "{name} ले {service} काममा समस्या रिपोर्ट गर्नुभयो। सहायता टोलीले सम्पर्क गर्नेछ।"),
                LinkTarget.Job)),
        ["booking.assignment-overdue"] = Rule("assignment.overdue",
            new Audience(Recipients.ProviderAdmins, new("Choose a worker", "The {service} job for {name} still has no worker.",
                "कामदार छान्नुहोस्", "{name} को {service} काममा अझै कामदार छानिएको छैन।"), LinkTarget.Job)),
        ["extra-work.flagged"] = Rule("extra-work.flagged",
            new Audience(Recipients.ProviderAdmins, new("Extra work needed",
                "Your worker says the {service} job for {name} needs extra work.",
                "थप काम चाहिन्छ", "तपाईंको कामदारका अनुसार {name} को {service} काममा थप काम चाहिन्छ।"), LinkTarget.Job)),
        ["quote.received"] = Rule("quote.received",
            new Audience(Recipients.Customer, new("New quote", "{name} sent a quote for {service}.",
                "नयाँ मूल्य प्रस्ताव", "{name} ले {service} को मूल्य प्रस्ताव पठाउनुभयो।"), LinkTarget.CustomerRequest)),
        ["quote.revised"] = Rule("quote.revised",
            new Audience(Recipients.Customer, new("Quote updated", "{name} updated their quote for {service}.",
                "मूल्य प्रस्ताव बदलियो", "{name} ले {service} को मूल्य प्रस्ताव बदल्नुभयो।"), LinkTarget.CustomerRequest)),
        ["quote.extra-work"] = Rule("quote.extra-work",
            new Audience(Recipients.Customer, new("New price to approve",
                "{name} sent a price for extra work on your {service} booking.",
                "स्वीकृतिका लागि नयाँ मूल्य", "{name} ले तपाईंको {service} बुकिङमा थप कामको मूल्य पठाउनुभयो।"),
                LinkTarget.BookingQuotes)),
        ["quote.withdrawn"] = Rule("quote.withdrawn",
            new Audience(Recipients.Customer, new("Price withdrawn", "{name} withdrew a price for {service}.",
                "मूल्य फिर्ता लिइयो", "{name} ले {service} को मूल्य फिर्ता लिनुभयो।"), LinkTarget.BookingQuotes)),
        ["quote.approved"] = Rule("quote.approved",
            new Audience(Recipients.ProviderSide, new("Price approved", "{name} approved your price for {service}.",
                "मूल्य स्वीकृत भयो", "{name} ले {service} को तपाईंको मूल्य स्वीकार गर्नुभयो।"), LinkTarget.Job)),
        ["quote.rejected"] = Rule("quote.rejected",
            new Audience(Recipients.ProviderSide, new("Price turned down", "{name} turned down your price for {service}.",
                "मूल्य अस्वीकार भयो", "{name} ले {service} को तपाईंको मूल्य अस्वीकार गर्नुभयो।"), LinkTarget.Job)),
        ["inspection-offer.received"] = Rule("inspection-offer.received",
            new Audience(Recipients.Customer, new("Inspection offered", "{name} offered an inspection visit for {service}.",
                "जाँच भ्रमणको प्रस्ताव", "{name} ले {service} का लागि जाँच भ्रमणको प्रस्ताव गर्नुभयो।"),
                LinkTarget.CustomerRequest)),
        ["inspection-offer.withdrawn"] = Rule("inspection-offer.withdrawn",
            new Audience(Recipients.Customer, new("Inspection offer withdrawn",
                "{name} withdrew their inspection offer for {service}.",
                "जाँच प्रस्ताव फिर्ता", "{name} ले {service} को जाँच प्रस्ताव फिर्ता लिनुभयो।"), LinkTarget.CustomerRequest)),
        ["job-request.new"] = Rule("job-request.new",
            new Audience(Recipients.RequestProviders, new("New quote request", "{name} asked for a quote for {service}.",
                "नयाँ मूल्य अनुरोध", "{name} ले {service} को मूल्य माग्नुभयो।"), LinkTarget.ProviderRequest)),
        ["job-request.expired"] = Rule("job-request.expired",
            new Audience(Recipients.Customer, new("Quote request closed", "Your quote request for {service} has closed.",
                "मूल्य अनुरोध बन्द भयो", "{service} को तपाईंको मूल्य अनुरोध बन्द भयो।"), LinkTarget.CustomerRequest)),
        ["job-request.reopened"] = Rule("job-request.reopened",
            new Audience(Recipients.Customer, new("Quote request open again",
                "Your quote request for {service} is open again. You can choose another quote.",
                "मूल्य अनुरोध फेरि खुल्यो", "{service} को तपाईंको मूल्य अनुरोध फेरि खुल्यो। अर्को प्रस्ताव छान्न सक्नुहुन्छ।"),
                LinkTarget.CustomerRequest)),
        ["job-request.cancelled"] = Rule("job-request.cancelled",
            new Audience(Recipients.RequestProviders, new("Quote request cancelled",
                "{name} cancelled the quote request for {service}.",
                "मूल्य अनुरोध रद्द भयो", "{name} ले {service} को मूल्य अनुरोध रद्द गर्नुभयो।"), LinkTarget.ProviderRequest)),
        ["case.created"] = Rule("case.about-you",
            new Audience(Recipients.CaseOtherParty, new("A report about a booking",
                "{name} sent a report about the {service} booking. Support will look into it.",
                "बुकिङबारे रिपोर्ट", "{name} ले {service} बुकिङबारे रिपोर्ट पठाउनुभयो। सहायता टोलीले हेर्नेछ।"), LinkTarget.Case)),
        ["case.message"] = Rule("case.message",
            new Audience(Recipients.CaseParties, new("New message on your case", "There is a new message on case {case}.",
                "तपाईंको केसमा नयाँ सन्देश", "केस {case} मा नयाँ सन्देश आयो।"), LinkTarget.Case)),
        ["case.updated"] = Rule("case.updated",
            new Audience(Recipients.CaseParties, new("Update on your case", "There is an update on case {case}.",
                "तपाईंको केसमा अपडेट", "केस {case} मा अपडेट आयो।"), LinkTarget.Case)),
        ["message.created"] = Rule("message.new",
            new Audience(Recipients.Customer, new("New message", "From {name} about the {service} booking.",
                "नयाँ सन्देश", "{service} बुकिङबारे {name} बाट।"), LinkTarget.BookingChat),
            new Audience(Recipients.ProviderSide, new("New message", "From {name} about the {service} job.",
                "नयाँ सन्देश", "{service} कामबारे {name} बाट।"), LinkTarget.JobChat)),
        ["payment.cash-recorded"] = Rule("payment.cash-recorded",
            new Audience(Recipients.Customer, new("Please confirm the cash",
                "{name} recorded the cash for your {service} booking. Please confirm the amount you paid.",
                "नगद पुष्टि गर्नुहोस्", "{name} ले तपाईंको {service} बुकिङको नगद रकम लेख्नुभयो। तपाईंले तिरेको रकम पुष्टि गर्नुहोस्।"),
                LinkTarget.Booking)),
        ["payment.paid"] = Rule("payment.paid",
            new Audience(Recipients.Customer, new("Payment received",
                "Your payment for the {service} booking is recorded. Your receipt is ready.",
                "भुक्तानी प्राप्त भयो", "{service} बुकिङको तपाईंको भुक्तानी दर्ता भयो। रसिद तयार छ।"), LinkTarget.Booking),
            new Audience(Recipients.ProviderSide, new("Payment received", "{name} paid for the {service} job.",
                "भुक्तानी प्राप्त भयो", "{name} ले {service} कामको भुक्तानी गर्नुभयो।"), LinkTarget.Job)),
        ["payment.cash-mismatch"] = Rule("payment.cash-mismatch",
            new Audience(Recipients.Customer, new("We'll check the amount",
                "The cash amounts for the {service} booking don't match. We'll review it; nobody is penalised automatically.",
                "रकम जाँच गरिनेछ", "{service} बुकिङको नगद रकम मिलेन। हामी हेर्नेछौं; कसैलाई स्वतः दण्ड हुँदैन।"),
                LinkTarget.Booking),
            new Audience(Recipients.ProviderSide, new("We'll check the amount",
                "The cash amounts for the {service} job for {name} don't match. We'll review it; nobody is penalised automatically.",
                "रकम जाँच गरिनेछ", "{name} को {service} कामको नगद रकम मिलेन। हामी हेर्नेछौं; कसैलाई स्वतः दण्ड हुँदैन।"),
                LinkTarget.Job)),
        ["refund.processed"] = Rule("refund.processed",
            new Audience(Recipients.Customer, new("Refund sent",
                "Your refund for the {service} booking has been sent.",
                "फिर्ता पठाइयो", "{service} बुकिङको तपाईंको रकम फिर्ता पठाइयो।"), LinkTarget.Booking)),
        ["payment.method-changed"] = Rule("payment.method-changed",
            new Audience(Recipients.ProviderSide, new("Payment method changed",
                "{name} changed how they will pay for the {service} job.",
                "भुक्तानी तरिका बदलियो", "{name} ले {service} कामको भुक्तानी तरिका बदल्नुभयो।"), LinkTarget.Job)),
        ["review.received"] = Rule("review.received",
            new Audience(Recipients.ProviderSide, new("New review", "{name} left a review for the {service} job.",
                "नयाँ समीक्षा", "{name} ले {service} कामको समीक्षा लेख्नुभयो।"), LinkTarget.ProviderReviews)),
    };

    public static EventRule? For(string messageType) => Rules.GetValueOrDefault(messageType);

    /// <summary>
    /// Notification types that also go by SMS (FR-NOT-002, D-101): the booking was accepted, cancelled (the person who
    /// cancelled is never told), the worker is on the way, a problem was reported. Kept short because every SMS costs.
    /// </summary>
    public static readonly IReadOnlySet<string> SmsTypes =
        new HashSet<string>(["booking.accepted", "booking.cancelled", "booking.en-route", "booking.disputed"], StringComparer.Ordinal);

    /// <summary>Every rule, for tests.</summary>
    internal static IReadOnlyDictionary<string, EventRule> All => Rules;

    private static EventRule Rule(string type, params Audience[] audiences) => new(type, audiences);
}
