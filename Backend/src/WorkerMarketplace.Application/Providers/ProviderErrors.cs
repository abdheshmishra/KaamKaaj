using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Error codes used by provider sign-up, verification and settings, and helpers that build the errors.</summary>
public static class ProviderErrors
{
    public const string ApplicationAlreadyOpen = "APPLICATION_ALREADY_OPEN";
    public const string IdentityConflict = "PROVIDER_IDENTITY_CONFLICT";
    public const string ReapplyNotYetAllowed = "REAPPLY_NOT_YET_ALLOWED";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string ApplicationIncomplete = "APPLICATION_INCOMPLETE";
    public const string TermsVersionOutdated = IdentityErrors.TermsVersionOutdated;
    public const string CompanyAlreadyRegistered = "COMPANY_ALREADY_REGISTERED";
    public const string RateOutOfRange = "RATE_OUT_OF_RANGE";
    public const string DocumentsMissing = "KYC_DOCUMENTS_MISSING";
    public const string ApplicantUnder18 = "APPLICANT_UNDER_18";
    public const string DateRangeInvalid = "DATE_RANGE_INVALID";

    private const string CheckFieldsMessage = "Please check the highlighted fields.";

    /// <summary>A validation error on one field, with one code.</summary>
    internal static AppException Field(string field, string code, string message = CheckFieldsMessage) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message,
            new Dictionary<string, string[]> { [field] = [code] });

    internal static AppException Conflict(string code, string message) => new(ErrorKind.Conflict, code, message);

    /// <summary>The company's registration or PAN/VAT number is taken. The other company is never named.</summary>
    internal static AppException CompanyTaken() =>
        Conflict(CompanyAlreadyRegistered, "This company is already registered. Please contact support.");

    /// <summary>
    /// A staff action on an application that is not in the right status (optionally naming who holds it).
    /// </summary>
    internal static AppException WrongState(ProviderApplication application, string? reviewer = null) =>
        new AppException(ErrorKind.Conflict, InvalidStateTransition,
                "This application is not in the right state for that.")
            .WithDetail("currentStatus", application.Status.ToString())
            .WithDetail("reviewer", reviewer);
}
