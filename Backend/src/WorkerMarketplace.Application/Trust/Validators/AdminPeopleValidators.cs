using FluentValidation;
using WorkerMarketplace.Application.Catalog.Validators;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Trust.Validators;

/// <summary>Shared rules for the admin search bodies: optional text of 2–100 characters, pages of 1–100.</summary>
internal static class AdminSearchRules
{
    public static readonly string[] UserSorts = ["createdAtUtc:desc", "createdAtUtc:asc", "name:asc"];

    public static void Text<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, string?>> q) =>
        validator.RuleFor(q)
            .Must(text => text is null || text.Trim().Length is >= 2 and <= 100)
            .WithErrorCode("MIN_LENGTH").WithMessage("Type at least 2 characters.");

    public static void Paging<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, int?>> page,
        System.Linq.Expressions.Expression<Func<T, int?>> pageSize)
    {
        validator.RuleFor(page).GreaterThanOrEqualTo(1).WithErrorCode("OUT_OF_RANGE");
        validator.RuleFor(pageSize).InclusiveBetween(1, 100).WithErrorCode("OUT_OF_RANGE");
    }

    public static bool AllOf<TEnum>(IReadOnlyList<string>? values) where TEnum : struct, Enum =>
        values is null || values.All(v => Enum.TryParse<TEnum>(v, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed));
}

public sealed class UserSearchRequestValidator : AbstractValidator<UserSearchRequest>
{
    public UserSearchRequestValidator()
    {
        AdminSearchRules.Text(this, x => x.Q);
        AdminSearchRules.Paging(this, x => x.Page, x => x.PageSize);
        RuleFor(x => x.Sort).Must(s => s is null || AdminSearchRules.UserSorts.Contains(s)).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.Filters!.Role).Must(AdminSearchRules.AllOf<RoleId>)
            .Must(roles => roles is null || !roles.Contains(nameof(RoleId.Admin)) && !roles.Contains(nameof(RoleId.SupportAgent)))
            .WithErrorCode("INVALID_VALUE").When(x => x.Filters is not null);
        RuleFor(x => x.Filters!.Status).Must(AdminSearchRules.AllOf<UserStatus>).WithErrorCode("INVALID_VALUE")
            .When(x => x.Filters is not null);
        RuleFor(x => x.Filters!.KycStatus)
            .Must(k => k is null || AdminSearchRules.AllOf<ApplicationStatus>([k])).WithErrorCode("INVALID_VALUE")
            .When(x => x.Filters is not null);
        RuleFor(x => x.Filters!.JoinedTo)
            .Must((request, to) => to is null || request.Filters!.JoinedFrom is null || to >= request.Filters.JoinedFrom)
            .WithErrorCode("DATE_RANGE_INVALID").When(x => x.Filters is not null);
    }
}

public sealed class ProviderSearchRequestValidator : AbstractValidator<ProviderSearchRequest>
{
    public ProviderSearchRequestValidator()
    {
        AdminSearchRules.Text(this, x => x.Q);
        AdminSearchRules.Paging(this, x => x.Page, x => x.PageSize);
        RuleFor(x => x.Filters!.Type).Must(AdminSearchRules.AllOf<ProviderType>).WithErrorCode("INVALID_VALUE")
            .When(x => x.Filters is not null);
        RuleFor(x => x.Filters!.Status).Must(AdminSearchRules.AllOf<ProviderStatus>).WithErrorCode("INVALID_VALUE")
            .When(x => x.Filters is not null);
    }
}

public sealed class RevealPhoneRequestValidator : AbstractValidator<RevealPhoneRequest>
{
    public RevealPhoneRequestValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}

public sealed class RestrictUserRequestValidator : AbstractValidator<RestrictUserRequest>
{
    public RestrictUserRequestValidator(Abstractions.IClock clock)
    {
        CatalogInputRules.RequireReason(this, x => x.Reason);
        RuleFor(x => x.Reason!.Code).NotEmpty().WithErrorCode("REQUIRED").OverridePropertyName("reason.code")
            .When(x => x.Reason is not null);
        RuleFor(x => x.EndsAtUtc).Must(end => end is null || end > clock.UtcNow.UtcDateTime)
            .WithErrorCode("OUT_OF_RANGE").WithMessage("The end must be in the future.");
    }
}

public sealed class SuspendRequestValidator : AbstractValidator<SuspendRequest>
{
    public SuspendRequestValidator()
    {
        CatalogInputRules.RequireReason(this, x => x.Reason);
        RuleFor(x => x.Reason!.Code).NotEmpty().WithErrorCode("REQUIRED").OverridePropertyName("reason.code")
            .When(x => x.Reason is not null);
    }
}

public sealed class ProviderSuspendRequestValidator : AbstractValidator<ProviderSuspendRequest>
{
    public ProviderSuspendRequestValidator()
    {
        CatalogInputRules.RequireReason(this, x => x.Reason);
        RuleFor(x => x.Reason!.Code).NotEmpty().WithErrorCode("REQUIRED").OverridePropertyName("reason.code")
            .When(x => x.Reason is not null);
    }
}

public sealed class LiftRequestValidator : AbstractValidator<LiftRequest>
{
    public LiftRequestValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}

public sealed class BookingSearchRequestValidator : AbstractValidator<BookingSearchRequest>
{
    public BookingSearchRequestValidator()
    {
        RuleFor(x => x.Q).NotEmpty().WithErrorCode("REQUIRED");
        AdminSearchRules.Text(this, x => x.Q);
        AdminSearchRules.Paging(this, x => x.Page, x => x.PageSize);
        RuleFor(x => x.Filters!.Status).Must(AdminSearchRules.AllOf<Core.Bookings.BookingStatus>)
            .WithErrorCode("INVALID_VALUE").When(x => x.Filters is not null);
    }
}

public sealed class AdminCancelRequestValidator : AbstractValidator<AdminCancelRequest>
{
    public AdminCancelRequestValidator()
    {
        CatalogInputRules.RequireReason(this, x => x.Reason);
        RuleFor(x => x.Reason!.Code).NotEmpty().WithErrorCode("REQUIRED").OverridePropertyName("reason.code")
            .When(x => x.Reason is not null);
    }
}

public sealed class CompleteManualRequestValidator : AbstractValidator<CompleteManualRequest>
{
    public CompleteManualRequestValidator()
    {
        CatalogInputRules.RequireReason(this, x => x.Reason);
        RuleFor(x => x.FollowUpCaseId).NotEmpty().WithErrorCode("REQUIRED");
    }
}
