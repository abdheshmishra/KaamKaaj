using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Discovery;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// Quick set-up for booking tests: signed-in customers with a saved address, and signed-in approved providers
/// (written straight into the database; sign-up and approval have their own tests).
/// </summary>
public sealed class BookingTestWorld
{
    private readonly AuthApiFactory _factory;

    private BookingTestWorld(AuthApiFactory factory, ProviderTestData data)
    {
        _factory = factory;
        Data = data;
        Providers = new SearchTestWorld(factory, data);
    }

    public ProviderTestData Data { get; }

    public SearchTestWorld Providers { get; }

    public static async Task<BookingTestWorld> CreateAsync(AuthApiFactory factory) =>
        new(factory, await ProviderTestData.CreateAsync(factory));

    /// <summary>An active customer with a default home address in the enabled ward.</summary>
    public async Task<TestCustomer> CustomerAsync(string fullName = "Sita Sharma",
        UserStatus status = UserStatus.Active)
    {
        var account = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], status, fullName: fullName);
        var address = new Address
        {
            UserId = account.UserId,
            Label = "Home",
            WardId = Data.EnabledWard,
            StreetLandmark = "Jhamsikhel, near Cafe 22",
            Latitude = 27.678912m,
            Longitude = 85.307341m,
            IsDefault = true,
        };
        await _factory.WithDbAsync(async db =>
        {
            db.Add(address);
            await db.SaveChangesAsync();
        });
        return new TestCustomer(account, address.PublicId);
    }

    /// <summary>An approved individual worker (works 08:00–18:00 every day), signed in on the provider app.</summary>
    public async Task<TestProvider> WorkerAsync(decimal rate = 600)
    {
        var provider = await Providers.WorkerAsync("Hari T.", rate);
        var account = await SignInAsync(provider.OwnerUserId, RoleId.IndividualWorker, ClientApp.ProviderApp,
            "Hari Thapa");
        return new TestProvider(provider, account);
    }

    /// <summary>
    /// An approved company, its admin signed in on the provider website, with this many free members.
    /// </summary>
    public async Task<TestProvider> CompanyAsync(int freeMembers)
    {
        var company = await Providers.CompanyAsync("Kathmandu Fixers");
        await _factory.WithDbAsync(async db =>
        {
            db.Add(new CompanyProfile
            {
                ProviderId = company.Id, LegalName = "Kathmandu Fixers Pvt Ltd", TradeName = "Kathmandu Fixers",
                RegistrationNo = "REG-" + company.Id, PanVatNo = "PAN-" + company.Id, OfficeAddressText = "Patan",
                ContactPhone = "+9779801111111", RepresentativeUserId = company.OwnerUserId,
                RepresentativeTitle = "Director",
            });
            db.Add(new CompanyMember
            {
                CompanyProviderId = company.Id, UserId = company.OwnerUserId, MemberRole = MemberRole.CompanyAdmin,
                JoinedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        for (var i = 0; i < freeMembers; i++)
        {
            await Providers.AssignableMemberAsync(company);
        }

        var admin = await SignInAsync(company.OwnerUserId, RoleId.CompanyAdmin, ClientApp.ProviderWeb,
            "Ramesh Shrestha");
        return new TestProvider(company, admin);
    }

    /// <summary>A company member who can take jobs (ID checked, on duty), signed in on the provider app.</summary>
    public async Task<TestAccount> MemberAsync(TestProvider company, string fullName)
    {
        var userId = await Providers.AssignableMemberAsync(company.Provider);
        return await SignInAsync(userId, RoleId.CompanyMember, ClientApp.ProviderApp, fullName);
    }

    /// <summary>The company admin also does jobs: ID checked, assignable and on duty.</summary>
    public Task MakeAdminAWorkerAsync(TestProvider company) =>
        _factory.WithDbAsync(async db =>
        {
            db.Add(SearchTestWorld.VerifiedWorker(company.Account.UserId));
            var admin = await db.Set<CompanyMember>().SingleAsync(m => m.UserId == company.Account.UserId);
            admin.CanBeAssigned = true;
            admin.IsOnDuty = true;
            await db.SaveChangesAsync();
        });

    /// <summary>Changes a member's team record, e.g. to take them off duty.</summary>
    public Task ChangeMemberAsync(TestAccount member, Action<CompanyMember> change) =>
        _factory.WithDbAsync(async db =>
        {
            change(await db.Set<CompanyMember>().SingleAsync(m => m.UserId == member.UserId));
            await db.SaveChangesAsync();
        });

    /// <summary>The commission for the test category from now on.</summary>
    public Task SetCommissionAsync(decimal percent) =>
        _factory.WithDbAsync(async db =>
        {
            var categoryId = await db.Set<Service>().Where(s => s.PublicId == Data.FixedService)
                .Select(s => s.CategoryId).SingleAsync();
            var now = _factory.Clock.UtcNow.UtcDateTime;

            // Only one rule per category is current: the old one ends when the new one starts.
            var current = await db.Set<CommissionRule>()
                .FirstOrDefaultAsync(r => r.CategoryId == categoryId && r.EffectiveTo == null);
            if (current is not null)
            {
                current.EffectiveTo = now;
            }

            db.Add(new CommissionRule { CategoryId = categoryId, CommissionPercent = percent, EffectiveFrom = now });
            await db.SaveChangesAsync();
        });

    /// <summary>
    /// A bookable slot tomorrow (Kathmandu) at the given local time, as long as the test service takes.
    /// </summary>
    public async Task<(DateTime Start, DateTime End)> TomorrowAsync(string localTime = "10:00")
    {
        var minutes = await _factory.WithDbValueAsync(db => db.Set<Service>()
            .Where(s => s.PublicId == Data.FixedService).Select(s => s.DefaultDurationMinutes).SingleAsync());
        var start = SearchTestWorld.NepalTimeToUtc(Providers.NepalToday().AddDays(1), localTime);
        return (start, start.AddMinutes(minutes));
    }

    /// <summary>The body of a booking request; the preview uses the same fields minus the last four.</summary>
    public object Request(TestCustomer customer, TestProvider provider, (DateTime Start, DateTime End) slot,
        decimal expectedTotal = 600) => new
    {
        serviceId = Data.FixedService,
        providerId = provider.Provider.PublicId,
        addressId = customer.AddressId,
        slotStartUtc = SearchTestWorld.Iso(slot.Start),
        slotEndUtc = SearchTestWorld.Iso(slot.End),
        description = "Kitchen tap leaking at the base.",
        paymentMethod = "Cash",
        expectedEstimatedTotal = expectedTotal,
    };

    public object Preview(TestCustomer customer, TestProvider provider, (DateTime Start, DateTime End) slot,
        int? quantity = null) => new
    {
        serviceId = Data.FixedService,
        providerId = provider.Provider.PublicId,
        addressId = customer.AddressId,
        slotStartUtc = SearchTestWorld.Iso(slot.Start),
        slotEndUtc = SearchTestWorld.Iso(slot.End),
        quantity,
    };

    private async Task<TestAccount> SignInAsync(long userId, RoleId role, ClientApp app, string fullName)
    {
        Guid publicId = default;
        await _factory.WithDbAsync(async db =>
        {
            var stored = await db.Set<User>().SingleAsync(u => u.Id == userId);
            stored.FullName = fullName;
            db.Add(new UserRole { UserId = stored.Id, RoleId = role, GrantedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            publicId = stored.PublicId;
        });
        var user = new TestAccount(userId, publicId, Guid.Empty, "", "");
        return await TestAccounts.AddSessionAsync(_factory, user, app, role);
    }
}

public sealed record TestCustomer(TestAccount Account, Guid AddressId);

public sealed record TestProvider(SeededProvider Provider, TestAccount Account);
