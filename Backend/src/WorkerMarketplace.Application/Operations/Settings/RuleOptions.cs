namespace WorkerMarketplace.Application.Operations.Settings;

/// <summary>
/// Limits that used to be constants in the code and are now admin settings (step 10.5, D-119): the completion
/// follow-up wait and the fraud rule limits. Defaults here; an admin's saved value overrides them.
/// </summary>
public sealed class RuleOptions
{
    public const string Section = "Rules";

    public int CompletionFollowUpHours { get; set; } = 48;
    public int FraudCustomerCancelLimit { get; set; } = 3;
    public int FraudCustomerCancelDays { get; set; } = 7;
    public int FraudProviderCancelLimit { get; set; } = 3;
    public int FraudProviderCancelDays { get; set; } = 30;
    public int FraudCashMismatchLimit { get; set; } = 2;
    public int FraudCashMismatchDays { get; set; } = 30;
    public int FraudOtpFailureLimit { get; set; } = 10;
    public int FraudOtpFailureHours { get; set; } = 24;
}
