namespace WorkerMarketplace.Infrastructure.WhatsApp;

/// <summary>WhatsApp settings, read from the "WhatsApp" section (D-131). The access token is a secret: never in Git.</summary>
public sealed class WhatsAppOptions
{
    public const string Section = "WhatsApp";

    /// <summary>
    /// <c>CloudApi</c> (Meta's WhatsApp Business Platform), <c>DevFile</c> (development only: messages go to the same
    /// file as development SMS) or <c>None</c> (codes fail with 503, booking messages are not queued).
    /// </summary>
    public string Provider { get; set; } = "None";

    /// <summary>"Phone number ID" from Meta's WhatsApp → API setup page (not the phone number itself).</summary>
    public string PhoneNumberId { get; set; } = "";

    /// <summary>"WhatsApp Business Account ID" from the same page; only needed to create templates.</summary>
    public string BusinessAccountId { get; set; } = "";

    public string AccessToken { get; set; } = "";

    public string GraphUrl { get; set; } = "https://graph.facebook.com";

    public string GraphVersion { get; set; } = "v27.0";

    /// <summary>Language the templates were created in.</summary>
    public string TemplateLanguage { get; set; } = "en";
}
