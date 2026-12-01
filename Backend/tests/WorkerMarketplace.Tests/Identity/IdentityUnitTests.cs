using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Application.Identity.Validators;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Api;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Sign-in building blocks that need no database.</summary>
public sealed class IdentityUnitTests
{
    [Theory]
    [InlineData("9841234567", "+9779841234567")]
    [InlineData("9741234567", "+9779741234567")]
    [InlineData("+9779841234567", "+9779841234567")]
    [InlineData("9779841234567", "+9779841234567")]
    [InlineData(" 984-123 4567 ", "+9779841234567")]
    [InlineData("९८४१२३४५६७", "+9779841234567")] // Devanagari digits
    public void Valid_nepal_mobile_numbers_are_normalised(string input, string expected)
    {
        Assert.True(PhoneNumber.TryNormalise(input, out var e164));
        Assert.Equal(expected, e164);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("9641234567")]    // not 97/98
    [InlineData("98412345678")]   // 11 digits
    [InlineData("+9198412345")]   // other country
    [InlineData("98412a4567")]
    public void Invalid_numbers_are_rejected(string? input) => Assert.False(PhoneNumber.TryNormalise(input, out _));

    [Fact]
    public void Otp_codes_are_six_digits()
    {
        for (var i = 0; i < 200; i++)
        {
            Assert.Matches("^[0-9]{6}$", Secrets.NewOtpCode());
        }
    }

    [Fact]
    public void Otp_hash_is_bound_to_phone_purpose_and_key()
    {
        var secrets = NewSecrets(TestKeys.OtpHashKey);
        var hash = secrets.HashOtp(OtpPurpose.Login, "+9779841234567", "123456");

        Assert.Equal(32, hash.Length);
        Assert.True(secrets.OtpMatches(hash, OtpPurpose.Login, "+9779841234567", "123456"));
        Assert.False(secrets.OtpMatches(hash, OtpPurpose.Login, "+9779841234567", "123457"));
        Assert.False(secrets.OtpMatches(hash, OtpPurpose.AccountDeletion, "+9779841234567", "123456"));
        Assert.False(secrets.OtpMatches(hash, OtpPurpose.Login, "+9779841234568", "123456"));
        Assert.False(NewSecrets(TestKeys.SigningKey).OtpMatches(hash, OtpPurpose.Login, "+9779841234567", "123456"));
    }

    [Fact]
    public void Refresh_tokens_are_random_and_only_a_hash_is_kept()
    {
        var a = Secrets.NewRefreshToken();
        var b = Secrets.NewRefreshToken();

        Assert.StartsWith("rt_", a, StringComparison.Ordinal);
        Assert.NotEqual(a, b);
        Assert.Equal(32, Secrets.HashToken(a).Length);
        Assert.Equal(Secrets.HashToken(a), Secrets.HashToken(a));
    }

    [Fact]
    public void Devanagari_code_digits_are_accepted() => Assert.Equal("482913", Secrets.NormaliseDigits("४८२९१३"));

    [Theory]
    [InlineData(ClientApp.CustomerApp, new[] { RoleId.Customer, RoleId.IndividualWorker }, RoleId.Customer)]
    [InlineData(ClientApp.ProviderApp, new[] { RoleId.Customer, RoleId.IndividualWorker }, RoleId.IndividualWorker)]
    [InlineData(ClientApp.ProviderApp, new[] { RoleId.Customer }, RoleId.Customer)]
    [InlineData(ClientApp.ProviderWeb, new[] { RoleId.Customer, RoleId.CompanyMember }, RoleId.CompanyMember)]
    public void Initial_role_depends_on_the_app(ClientApp app, RoleId[] roles, RoleId expected) =>
        Assert.Equal(expected, SignInService.InitialRole(app, roles));

    [Fact]
    public void Access_token_has_contract_claims_and_no_internal_id()
    {
        var now = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);
        var issuer = new JwtAccessTokenIssuer(Options.Create(new AuthOptions { SigningKey = TestKeys.SigningKey }), new FixedClock(now));
        var user = Guid.CreateVersion7();
        var session = Guid.CreateVersion7();

        var token = issuer.Issue(new AccessTokenRequest(user, session, RoleId.Customer, "ne", []));
        var jwt = new JsonWebToken(token.Token);

        Assert.Equal(user.ToString(), jwt.Subject);
        Assert.Equal(session.ToString(), jwt.GetClaim("sid").Value);
        Assert.Equal("Customer", jwt.GetClaim("role").Value);
        Assert.Equal("ne", jwt.GetClaim("lang").Value);
        Assert.Equal(now.UtcDateTime.AddMinutes(15), token.ExpiresAtUtc);
        Assert.DoesNotContain(jwt.Claims, c => c.Type == AuthClaims.InternalUserId);
    }

    [Fact]
    public void Send_otp_rejects_bad_phone_and_other_purposes()
    {
        var validator = new SendOtpRequestValidator();

        Assert.True(validator.Validate(new SendOtpRequest(OtpPurpose.Login, "9841234567", null)).IsValid);
        var bad = validator.Validate(new SendOtpRequest(OtpPurpose.Login, "12345", null));
        Assert.Contains(bad.Errors, e => e.PropertyName == "Phone" && e.ErrorCode == "PHONE_INVALID");
        Assert.False(validator.Validate(new SendOtpRequest(OtpPurpose.PhoneChangeNew, "9841234567", null)).IsValid);
    }

    private static Secrets NewSecrets(string key) => new(Options.Create(new OtpOptions { HashKey = key }));

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
