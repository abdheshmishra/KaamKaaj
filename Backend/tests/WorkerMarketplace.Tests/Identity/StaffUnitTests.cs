using Microsoft.Extensions.Options;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Application.Identity.Validators;
using WorkerMarketplace.Tests.Api;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Staff sign-in building blocks that need no database.</summary>
public sealed class StaffUnitTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc);
    private readonly Secrets _secrets = new(Options.Create(new OtpOptions { HashKey = TestKeys.OtpHashKey }));

    [Fact]
    public void Challenge_round_trips_until_it_expires()
    {
        var challenge = _secrets.NewChallenge(42, Now.AddMinutes(5));

        var readNow = _secrets.ReadChallenge(challenge, Now);
        var readAtExpiry = _secrets.ReadChallenge(challenge, Now.AddMinutes(5));

        Assert.StartsWith("ch_", challenge, StringComparison.Ordinal);
        Assert.Equal(42, readNow);
        Assert.Null(readAtExpiry);
    }

    [Fact]
    public void Tampered_or_foreign_challenges_are_rejected()
    {
        var challenge = _secrets.NewChallenge(42, Now.AddMinutes(5));
        var tampered = challenge[..^2] + (challenge[^2] == 'A' ? "B" : "A") + challenge[^1];
        var otherKey = new Secrets(Options.Create(new OtpOptions { HashKey = TestKeys.SigningKey }));

        Assert.Null(_secrets.ReadChallenge(tampered, Now));
        Assert.Null(otherKey.ReadChallenge(challenge, Now));
        Assert.Null(_secrets.ReadChallenge("ch_not-base64!", Now));
        Assert.Null(_secrets.ReadChallenge(null, Now));
    }

    [Theory]
    [InlineData("+9779812345612", "+977 98XX-XXX-X12")]
    [InlineData("bad", "+977 XXXX-XXX-XXX")]
    public void Phone_is_masked(string phone, string expected) =>
        Assert.Equal(expected, StaffSignInService.MaskPhone(phone));

    [Theory]
    [InlineData("anita.k@ops.example.com", "an•••@ops.example.com")]
    [InlineData("a@x.com", "a•••@x.com")]
    public void Email_is_masked(string email, string expected) =>
        Assert.Equal(expected, StaffPasswordLinkService.MaskEmail(email));

    [Theory]
    [InlineData("/api/v1/auth/staff/password-links/pl_secret123", "/api/v1/auth/staff/password-links/{token}")]
    [InlineData("/api/v1/company/invitations/abc/accept", "/api/v1/company/invitations/{token}/accept")]
    [InlineData("/api/v1/auth/me", "/api/v1/auth/me")]
    public void Secret_path_parts_are_hidden_in_logs(string path, string expected) =>
        Assert.Equal(expected, LogRedaction.Path(path));

    [Fact]
    public void Password_rule_is_12_to_256_characters()
    {
        var validator = new SetStaffPasswordRequestValidator(Options.Create(new StaffOptions()));

        var tooShort = validator.Validate(PasswordRequest(11));
        var shortest = validator.Validate(PasswordRequest(12));
        var tooLong = validator.Validate(PasswordRequest(257));

        Assert.False(tooShort.IsValid);
        Assert.True(shortest.IsValid);
        Assert.False(tooLong.IsValid);
    }

    private static SetStaffPasswordRequest PasswordRequest(int length) => new("pl_x", new string('a', length));
}
