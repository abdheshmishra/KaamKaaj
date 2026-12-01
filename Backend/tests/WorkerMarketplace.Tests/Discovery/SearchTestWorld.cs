using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;

namespace WorkerMarketplace.Tests.Discovery;

/// <summary>
/// Quick set-up for search tests: approved providers written straight into the database (the full sign-up and
/// approval flow has its own tests), and helpers for Kathmandu times.
/// </summary>
public sealed class SearchTestWorld(AuthApiFactory factory, ProviderTestData data)
{
    public ProviderTestData Data { get; } = data;

    /// <summary>
    /// An approved, on-duty individual worker offering the test fixed-price service in the enabled ward, working
    /// 08:00–18:00 every day.
    /// </summary>
    public async Task<SeededProvider> WorkerAsync(string displayName, decimal rate = 600, decimal? rating = null,
        int ratingCount = 0, int completedJobs = 0)
    {
        SeededProvider? seeded = null;
        await factory.WithDbAsync(async db =>
        {
            var owner = await NewUserAsync(db);
            db.Add(VerifiedWorker(owner.Id));
            var provider = new Provider
            {
                Type = ProviderType.Individual,
                OwnerUserId = owner.Id,
                DisplayName = displayName,
                Status = ProviderStatus.Approved,
                IsOnDuty = true,
                RatingAverage = rating,
                RatingCount = ratingCount,
                CompletedJobCount = completedJobs,
                MemberSince = new DateOnly(2026, 1, 1),
            };
            db.Add(provider);
            await db.SaveChangesAsync();
            await OfferAsync(db, provider.Id, rate);
            seeded = new SeededProvider(provider.Id, provider.PublicId, owner.Id);
        });
        return seeded!;
    }

    /// <summary>An approved company with the same offer and hours, and no members yet.</summary>
    public async Task<SeededProvider> CompanyAsync(string tradeName, decimal rate = 700)
    {
        SeededProvider? seeded = null;
        await factory.WithDbAsync(async db =>
        {
            var owner = await NewUserAsync(db);
            var company = new Provider
            {
                Type = ProviderType.Company,
                OwnerUserId = owner.Id,
                DisplayName = tradeName,
                Status = ProviderStatus.Approved,
            };
            db.Add(company);
            await db.SaveChangesAsync();
            await OfferAsync(db, company.Id, rate);
            seeded = new SeededProvider(company.Id, company.PublicId, owner.Id);
        });
        return seeded!;
    }

    /// <summary>A member who can take jobs: ID checked, assignable and on duty. Returns the member's user id.</summary>
    public async Task<long> AssignableMemberAsync(SeededProvider company)
    {
        long userId = 0;
        await factory.WithDbAsync(async db =>
        {
            var user = await NewUserAsync(db);
            db.Add(VerifiedWorker(user.Id));
            db.Add(new CompanyMember
            {
                CompanyProviderId = company.Id,
                UserId = user.Id,
                MemberRole = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
                CanBeAssigned = true,
                IsOnDuty = true,
            });
            await db.SaveChangesAsync();
            userId = user.Id;
        });
        return userId;
    }

    public Task ChangeProviderAsync(SeededProvider provider, Action<Provider> change) =>
        factory.WithDbAsync(async db =>
        {
            change(await db.Set<Provider>().SingleAsync(p => p.Id == provider.Id));
            await db.SaveChangesAsync();
        });

    public Task ChangeOwnerAsync(SeededProvider provider, Action<User> change) =>
        factory.WithDbAsync(async db =>
        {
            change(await db.Set<User>().SingleAsync(u => u.Id == provider.OwnerUserId));
            await db.SaveChangesAsync();
        });

    public Task ChangeWorkerProfileAsync(long userId, Action<WorkerProfile> change) =>
        factory.WithDbAsync(async db =>
        {
            change(await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == userId));
            await db.SaveChangesAsync();
        });

    public Task ChangeRateAsync(SeededProvider provider, Action<ProviderService> change) =>
        factory.WithDbAsync(async db =>
        {
            change(await db.Set<ProviderService>().SingleAsync(s => s.ProviderId == provider.Id));
            await db.SaveChangesAsync();
        });

    /// <summary>A day off for the provider (or, with a member, the member's own day off).</summary>
    public Task AddDayOffAsync(SeededProvider provider, DateOnly date, long? memberUserId = null) =>
        factory.WithDbAsync(async db =>
        {
            db.Add(new DayOff { ProviderId = provider.Id, MemberUserId = memberUserId, OffDate = date });
            await db.SaveChangesAsync();
        });

    /// <summary>Own weekly hours for a company member (every day, the given range).</summary>
    public Task SetMemberHoursAsync(SeededProvider company, long memberUserId, string start, string end) =>
        factory.WithDbAsync(async db =>
        {
            for (byte day = 0; day < 7; day++)
            {
                db.Add(new AvailabilityRule
                {
                    ProviderId = company.Id,
                    MemberUserId = memberUserId,
                    DayOfWeek = day,
                    StartTime = TimeOnly.Parse(start, System.Globalization.CultureInfo.InvariantCulture),
                    EndTime = TimeOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture),
                });
            }

            await db.SaveChangesAsync();
        });

    /// <summary>
    /// Adds a label. A skill label needs a category: the test service's category, or another one when
    /// <paramref name="forTestCategory"/> is false.
    /// </summary>
    public Task AddBadgeAsync(SeededProvider provider, BadgeType badge, bool forTestCategory = false) =>
        factory.WithDbAsync(async db =>
        {
            int? categoryId = null;
            if (badge == BadgeType.SkillChecked)
            {
                var testCategoryId = await db.Set<Service>().Where(s => s.PublicId == Data.FixedService)
                    .Select(s => s.CategoryId).SingleAsync();
                categoryId = forTestCategory
                    ? testCategoryId
                    : await db.Set<ServiceCategory>().Where(c => c.Id != testCategoryId).Select(c => c.Id).FirstAsync();
            }

            db.Add(new ProviderBadge
            {
                ProviderId = provider.Id, Badge = badge, CategoryId = categoryId, GrantedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });

    /// <summary>A per-hour service in the test category (rates 300–600 per hour, at least 2 hours).</summary>
    public async Task<Guid> PerHourServiceAsync()
    {
        var publicId = Guid.Empty;
        await factory.WithDbAsync(async db =>
        {
            var categoryId = await db.Set<Service>().Where(s => s.PublicId == Data.FixedService)
                .Select(s => s.CategoryId).SingleAsync();
            var service = new Service
            {
                CategoryId = categoryId,
                NameEn = "Cleaning per hour (test)",
                NameNe = "सफाइ",
                BookingMode = BookingMode.FixedPrice,
                PriceBasis = PriceBasis.PerHour,
                MinHours = 2,
                MinPrice = 300,
                MaxPrice = 600,
                IsActive = true,
            };
            db.Add(service);
            await db.SaveChangesAsync();
            publicId = service.PublicId;
        });
        return publicId;
    }

    // ---------- Kathmandu time ----------

    /// <summary>Today in Kathmandu by the test clock.</summary>
    public DateOnly NepalToday() => DateOnly.FromDateTime(factory.Clock.UtcNow.UtcDateTime.AddMinutes(345));

    /// <summary>The UTC moment of a Kathmandu date and time ("10:00").</summary>
    public static DateTime NepalTimeToUtc(DateOnly date, string localTime) =>
        DateTime.SpecifyKind(
            date.ToDateTime(TimeOnly.Parse(localTime, System.Globalization.CultureInfo.InvariantCulture))
                .AddMinutes(-345),
            DateTimeKind.Utc);

    public static string Iso(DateTime utc) =>
        utc.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);

    // ---------- private ----------

    private static async Task<User> NewUserAsync(DbContext db)
    {
        var user = new User { PhoneNumber = "+977" + AuthApiFactory.RandomPhone(), Status = UserStatus.Active };
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static WorkerProfile VerifiedWorker(long userId) => new()
    {
        UserId = userId,
        LegalFullName = "Test Worker",
        DateOfBirth = new DateOnly(1990, 1, 1),
        AddressText = "Patan",
        EmergencyContactName = "Ram",
        EmergencyContactPhone = "+9779851000001",
        IdVerifiedAt = DateTime.UtcNow,
    };

    private async Task OfferAsync(DbContext db, long providerId, decimal rate)
    {
        var serviceId = await db.Set<Service>().Where(s => s.PublicId == Data.FixedService).Select(s => s.Id)
            .SingleAsync();
        db.Add(new ProviderService { ProviderId = providerId, ServiceId = serviceId, Rate = rate });
        db.Add(new ProviderServiceArea { ProviderId = providerId, WardId = Data.EnabledWard });
        for (byte day = 0; day < 7; day++)
        {
            db.Add(new AvailabilityRule
            {
                ProviderId = providerId, DayOfWeek = day, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(18, 0),
            });
        }

        await db.SaveChangesAsync();
    }
}

public sealed record SeededProvider(long Id, Guid PublicId, long OwnerUserId);
