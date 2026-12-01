using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>A signed-in test user: database rows plus a real access token and refresh token.</summary>
public sealed record TestAccount(long UserId, Guid PublicId, Guid SessionId, string AccessToken, string RefreshToken);

/// <summary>Creates users with chosen roles/status/permissions directly in the test transaction.</summary>
public static class TestAccounts
{
    public static async Task<TestAccount> CreateAsync(AuthApiFactory factory, RoleId[] roles,
        UserStatus status = UserStatus.Active, string[]? staffPermissions = null, ClientApp app = ClientApp.CustomerApp,
        RoleId activeRole = RoleId.Customer, string? fullName = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var isStaff = staffPermissions is not null;
        User? user = null;
        await factory.WithDbAsync(async db =>
        {
            user = new User
            {
                PhoneNumber = "+977" + AuthApiFactory.RandomPhone(), Status = status, IsStaff = isStaff, FullName = fullName,
                Email = isStaff ? $"staff-{Guid.NewGuid():N}@example.com" : null,
            };
            var granter = new User { Email = $"granter-{Guid.NewGuid():N}@example.com", IsStaff = true, Status = UserStatus.Active };
            db.AddRange(user, granter);
            await db.SaveChangesAsync();
            foreach (var role in roles)
            {
                db.Add(new UserRole { UserId = user.Id, RoleId = role, GrantedAtUtc = DateTime.UtcNow });
            }

            foreach (var code in staffPermissions ?? [])
            {
                var permissionId = await db.Set<Permission>().Where(p => p.Code == code).Select(p => p.Id).SingleAsync();
                db.Add(new StaffPermission { UserId = user.Id, PermissionId = permissionId, GrantedByUserId = granter.Id, GrantedAtUtc = DateTime.UtcNow });
            }

            await db.SaveChangesAsync();
        });
        return await AddSessionAsync(factory, new TestAccount(user!.Id, user.PublicId, Guid.Empty, "", ""), app, activeRole,
            staffPermissions ?? []);
    }

    /// <summary>A staff member signed in on the admin website with the given permissions.</summary>
    public static Task<TestAccount> StaffAsync(AuthApiFactory factory, params string[] permissions) =>
        CreateAsync(factory, [RoleId.Admin], staffPermissions: permissions, app: ClientApp.AdminWeb, activeRole: RoleId.Admin,
            fullName: "Test Admin");

    public static async Task<TestAccount> AddSessionAsync(AuthApiFactory factory, TestAccount user, ClientApp app,
        RoleId activeRole = RoleId.Customer, string[]? permissions = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(user);
        var refresh = Secrets.NewRefreshToken();
        UserSession? session = null;
        await factory.WithDbAsync(async db =>
        {
            session = new UserSession { UserId = user.UserId, ActiveRoleId = activeRole, App = app, LastSeenAtUtc = DateTime.UtcNow };
            db.Add(session);
            await db.SaveChangesAsync();
            db.Add(new RefreshToken
            {
                SessionId = session.Id, UserId = user.UserId, TokenHash = Secrets.HashToken(refresh),
                FamilyId = Guid.CreateVersion7(), ExpiresAtUtc = factory.Clock.UtcNow.UtcDateTime.AddDays(30),
            });
            await db.SaveChangesAsync();
        });
        var issuer = factory.Services.GetRequiredService<IAccessTokenIssuer>();
        var access = issuer.Issue(new AccessTokenRequest(user.PublicId, session!.PublicId, activeRole, "en", permissions ?? []));
        return user with { SessionId = session.PublicId, AccessToken = access.Token, RefreshToken = refresh };
    }

    /// <summary>Sends a request as this account, optionally with an Idempotency-Key, If-Match and Accept-Language.</summary>
    public static Task<HttpResponseMessage> SendAsync(this HttpClient client, TestAccount? account, HttpMethod method, string url,
        object? body = null, bool idempotencyKey = false, string? ifMatch = null, string? language = null,
        IDictionary<string, string>? headers = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        var request = new HttpRequestMessage(method, url);
        if (account is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
        }

        if (idempotencyKey)
        {
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        }

        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", "\"" + ifMatch + "\"");
        }

        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        foreach (var (name, value) in headers ?? new Dictionary<string, string>())
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }
}
