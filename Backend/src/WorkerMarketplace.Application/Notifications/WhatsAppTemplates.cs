using System.Globalization;

namespace WorkerMarketplace.Application.Notifications;

/// <summary>Who a WhatsApp booking message is for; each gets their own text.</summary>
public enum WhatsAppAudience
{
    Customer,
    Provider,
    Admin,
}

/// <param name="Name">Template name at Meta (lower case letters, digits and _).</param>
/// <param name="Body">
/// The text with gaps {{1}}…{{5}}. Meta's rules: no gap at the very start or end, gaps numbered without holes.
/// </param>
/// <param name="Samples">Example values Meta's reviewers see.</param>
public sealed record WhatsAppTemplate(string Name, string Body, IReadOnlyList<string> Samples)
{
    public string Fill(IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var text = Body;
        for (var i = 0; i < values.Count; i++)
        {
            text = text.Replace("{{" + (i + 1).ToString(CultureInfo.InvariantCulture) + "}}", values[i], StringComparison.Ordinal);
        }

        return text;
    }
}

/// <summary>
/// The WhatsApp texts for a booking made, accepted and finished (D-131). English only: Nepali is not on Meta's list of
/// template languages. Every text has the same five gaps so one piece of code fills them all: {{1}} booking number,
/// {{2}} service, {{3}} customer's first name, {{4}} provider, {{5}} day and time. Never addresses, phone numbers,
/// amounts or codes. After Meta has approved a text, change it only under a new name.
/// </summary>
public static class WhatsAppTemplates
{
    public const string Requested = "booking.requested";
    public const string Accepted = "booking.accepted";

    /// <summary>The provider pressed "work finished"; the customer now checks it.</summary>
    public const string Finished = "booking.work-submitted";

    /// <summary>The sign-in code template: its text is written by Meta, we only choose the name.</summary>
    public const string CodeTemplateName = "wm_sign_in_code";

    private static readonly string[] Samples = ["WM-10001", "Tap repair", "Asha", "Sita", "Fri 1 Jan 2027, 10:00 AM"];

    private static readonly Dictionary<(string Event, WhatsAppAudience Audience), WhatsAppTemplate> All = new()
    {
        [(Requested, WhatsAppAudience.Customer)] = New("wm_booking_requested_customer",
            "Booking {{1}} is sent. Hello {{3}}, you asked {{4}} for {{2}} on {{5}}. We will message you here when they answer."),
        [(Requested, WhatsAppAudience.Provider)] = New("wm_booking_requested_provider",
            "New booking request {{1}}. Hello {{4}}, {{3}} asked for {{2}} on {{5}}. Open the app to accept or decline it."),
        [(Requested, WhatsAppAudience.Admin)] = New("wm_booking_requested_admin",
            "New booking {{1}}. Customer {{3}} asked {{4}} for {{2}} on {{5}}. See the admin website for details."),
        [(Accepted, WhatsAppAudience.Customer)] = New("wm_booking_accepted_customer",
            "Booking {{1}} is accepted. Hello {{3}}, {{4}} will come for {{2}} on {{5}}. Open the app to see the details."),
        [(Accepted, WhatsAppAudience.Provider)] = New("wm_booking_accepted_provider",
            "You accepted booking {{1}}. Hello {{4}}, your {{2}} job for {{3}} is on {{5}}. Open the app to see the address."),
        [(Accepted, WhatsAppAudience.Admin)] = New("wm_booking_accepted_admin",
            "Booking {{1}} is accepted. {{4}} will do {{2}} for customer {{3}} on {{5}}. See the admin website for details."),
        [(Finished, WhatsAppAudience.Customer)] = New("wm_work_finished_customer",
            "Work is finished on booking {{1}}. Hello {{3}}, {{4}} finished the {{2}} job booked for {{5}}. Please check the work and confirm it in the app."),
        [(Finished, WhatsAppAudience.Provider)] = New("wm_work_finished_provider",
            "You finished the work on booking {{1}}. Hello {{4}}, we asked {{3}} to check the {{2}} job booked for {{5}}. We will tell you in the app when they confirm."),
        [(Finished, WhatsAppAudience.Admin)] = New("wm_work_finished_admin",
            "Work is finished on booking {{1}}. {{4}} finished {{2}} for customer {{3}}, booked for {{5}}. The customer has been asked to confirm it."),
    };

    public static IEnumerable<WhatsAppTemplate> Updates => All.Values;

    public static bool Covers(string eventType) => eventType is Requested or Accepted or Finished;

    public static WhatsAppTemplate For(string eventType, WhatsAppAudience audience) => All[(eventType, audience)];

    private static WhatsAppTemplate New(string name, string body) => new(name, body, Samples);
}
