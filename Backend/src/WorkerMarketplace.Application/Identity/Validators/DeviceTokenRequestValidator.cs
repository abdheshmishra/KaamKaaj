using FluentValidation;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Validators;

public sealed class DeviceTokenRequestValidator : AbstractValidator<DeviceTokenRequest>
{
    public DeviceTokenRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(DeviceTokenRules.MaxTokenLength).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Platform).NotEmpty().WithErrorCode("REQUIRED")
            .Must(p => p is null || IdentityCodes.DevicePlatforms.Contains(p)).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.App).NotEmpty().WithErrorCode("REQUIRED")
            .Must(a => a is null || Enum.TryParse<ClientApp>(a, ignoreCase: false, out _)).WithErrorCode("INVALID_VALUE");
    }
}

public sealed class DisableDeviceTokenRequestValidator : AbstractValidator<DisableDeviceTokenRequest>
{
    public DisableDeviceTokenRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(DeviceTokenRules.MaxTokenLength).WithErrorCode("MAX_LENGTH");
    }
}

internal static class DeviceTokenRules
{
    public const int MaxTokenLength = 512;
}
