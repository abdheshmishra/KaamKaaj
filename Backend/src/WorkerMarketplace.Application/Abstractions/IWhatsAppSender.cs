namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// Sends WhatsApp messages from the business number (D-131). WhatsApp lets a business start a conversation only with
/// texts Meta approved beforehand ("templates"), so callers name a template and give the values for its gaps.
/// Implementations must never log codes, values or phone numbers.
/// </summary>
public interface IWhatsAppSender
{
    /// <summary>Sends a one-time code with the approved sign-in template.</summary>
    Task SendCodeAsync(string phoneNumberE164, string code, int expiryMinutes, CancellationToken cancellationToken);

    /// <summary>Sends one booking update.</summary>
    Task SendUpdateAsync(string phoneNumberE164, WhatsAppMessage message, CancellationToken cancellationToken);

    /// <summary>False when WhatsApp is not set up: booking updates are then not queued at all.</summary>
    bool IsConfigured { get; }
}

/// <param name="Template">Name of the approved template.</param>
/// <param name="Values">What goes in {{1}}, {{2}}, …, in order; never empty texts or line breaks (Meta refuses them).</param>
/// <param name="Text">The finished text, for the development file.</param>
public sealed record WhatsAppMessage(string Template, IReadOnlyList<string> Values, string Text);

/// <summary>WhatsApp will never deliver this one (no WhatsApp on the number, not on the test list): don't try again.</summary>
public sealed class WhatsAppUndeliverableException : Exception
{
    public WhatsAppUndeliverableException()
    {
    }

    public WhatsAppUndeliverableException(string message) : base(message)
    {
    }

    public WhatsAppUndeliverableException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
