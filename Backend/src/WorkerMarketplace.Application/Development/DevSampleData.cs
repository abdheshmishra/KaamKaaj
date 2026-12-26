using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Development;

/// <summary>
/// Clearly fake data so the web app can be tried by hand while the real ward list and catalog are not loaded yet
/// (KI-009, KI-011; D-067). Everything is named "(sample)" and lives in the 8xx area range, apart from real Nepal
/// areas (1–7 provinces) and from the tests' 9xx range. Run only in Development, by the <c>seed-dev-data</c> command;
/// never for launch data. Running it again changes nothing.
/// </summary>
public sealed class DevSampleData(IAppDbContext db, IClock clock)
{
    public const short ProvinceId = 801;
    public const short DistrictId = 8001;
    public const int MunicipalityId = 80001;
    public const int WardCount = 5;

    private static readonly SampleService[] Services =
    [
        new("Plumbing (sample)", "प्लम्बिङ (नमुना)", "Tap repair (sample)", "धारा मर्मत (नमुना)",
            BookingMode.Both, PriceBasis.Fixed, 400, 900, null),
        new("Plumbing (sample)", "प्लम्बिङ (नमुना)", "Bathroom refit (sample)", "बाथरुम मर्मत (नमुना)",
            BookingMode.Quotation, null, null, null, null),
        new("Electrical (sample)", "बिजुली (नमुना)", "Ceiling fan fitting (sample)", "सिलिङ फ्यान जडान (नमुना)",
            BookingMode.Both, PriceBasis.Fixed, 500, 1200, null),
        new("Electrical (sample)", "बिजुली (नमुना)", "House wiring check (sample)", "घरको तार जाँच (नमुना)",
            BookingMode.Quotation, null, null, null, null),
        new("Cleaning (sample)", "सरसफाइ (नमुना)", "Home cleaning per hour (sample)", "घर सफाइ प्रति घण्टा (नमुना)",
            BookingMode.FixedPrice, PriceBasis.PerHour, 300, 600, 2),
    ];

    private static readonly SampleWorker[] Workers =
    [
        new("Sita S. (sample)", "+9779800000101", 0.2m),
        new("Hari T. (sample)", "+9779800000102", 0.5m),
        new("Maya G. (sample)", "+9779800000103", 0.8m),
    ];

    /// <summary>Adds the sample data unless it is already there; without people, only areas and services.</summary>
    public async Task<DevSampleDataResult> SeedAsync(CancellationToken cancellationToken, bool withPeople = true)
    {
        if (await db.Set<Province>().AnyAsync(p => p.Id == ProvinceId, cancellationToken).ConfigureAwait(false))
        {
            if (!withPeople)
            {
                return new DevSampleDataResult(AlreadyPresent: true, 0, 0, 0);
            }

            // Data from before the role fix: give sample workers their worker role if it is missing.
            var fixedRoles = await EnsureWorkerRolesAsync(cancellationToken).ConfigureAwait(false);
            var companyAdded = await EnsureCompanyAsync(cancellationToken).ConfigureAwait(false);
            return new DevSampleDataResult(AlreadyPresent: true, 0, 0, 0)
            {
                RolesAdded = fixedRoles, CompanyAdded = companyAdded,
            };
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(ct).ConfigureAwait(false);

            var wardIds = await AddAreaAsync(ct).ConfigureAwait(false);
            var services = await AddCatalogAsync(ct).ConfigureAwait(false);
            var workers = withPeople ? Workers : [];
            foreach (var worker in workers)
            {
                await AddWorkerAsync(worker, wardIds, services, ct).ConfigureAwait(false);
            }

            var companyAdded = withPeople && await EnsureCompanyAsync(ct).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(ct).ConfigureAwait(false);
            return new DevSampleDataResult(false, wardIds.Count, services.Count, workers.Length)
            {
                CompanyAdded = companyAdded,
            };
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>First phone number of the extra load-test workers (+9779810000001, …); never a real number range.</summary>
    public const long LoadWorkerPhoneStart = 9779810000001;

    /// <summary>
    /// For the load test only (step 11.4, D-127): adds extra sample workers, "Load worker N (sample)", each like the
    /// three sample workers (every sample service and ward, 08:00–18:00). Needs the sample data first. Workers already
    /// added are kept, so running it again only tops up to the count. Returns how many were added.
    /// </summary>
    public async Task<int> AddLoadWorkersAsync(int count, CancellationToken ct)
    {
        if (!await db.Set<Province>().AnyAsync(p => p.Id == ProvinceId, ct).ConfigureAwait(false))
        {
            throw new InvalidOperationException("Run seed-dev-data first: the load workers use the sample areas.");
        }

        var wardIds = await db.Set<Ward>().Where(w => w.MunicipalityId == MunicipalityId)
            .Select(w => w.Id).ToListAsync(ct).ConfigureAwait(false);
        var serviceNames = Services.Select(s => s.NameEn).ToList();
        var services = await db.Set<Service>().Where(s => serviceNames.Contains(s.NameEn))
            .ToListAsync(ct).ConfigureAwait(false);
        var phones = Enumerable.Range(0, count)
            .Select(i => "+" + (LoadWorkerPhoneStart + i).ToString(System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        var existing = (await db.Set<User>().Where(u => phones.Contains(u.PhoneNumber!))
            .Select(u => u.PhoneNumber!).ToListAsync(ct).ConfigureAwait(false)).ToHashSet(StringComparer.Ordinal);

        var added = 0;
        for (var i = 0; i < count; i++)
        {
            if (existing.Contains(phones[i]))
            {
                continue;
            }

            var share = 0.1m + (i % 9) * 0.1m;
            await AddWorkerAsync(new SampleWorker($"Load worker {i + 1} (sample)", phones[i], share), wardIds, services, ct)
                .ConfigureAwait(false);
            added++;
        }

        return added;
    }

    private async Task<List<int>> AddAreaAsync(CancellationToken ct)
    {
        db.Set<Province>().Add(new Province { Id = ProvinceId, NameEn = "Sample Province", NameNe = "नमुना प्रदेश" });
        db.Set<District>().Add(new District
        {
            Id = DistrictId, ProvinceId = ProvinceId, NameEn = "Sample District", NameNe = "नमुना जिल्ला",
        });
        db.Set<Municipality>().Add(new Municipality
        {
            Id = MunicipalityId,
            DistrictId = DistrictId,
            NameEn = "Sample Metro",
            NameNe = "नमुना महानगर",
            Type = MunicipalityType.Metropolitan,
        });
        var wards = Enumerable.Range(1, WardCount)
            .Select(no => new Ward { MunicipalityId = MunicipalityId, WardNo = (byte)no, IsEnabled = true })
            .ToList();
        db.Set<Ward>().AddRange(wards);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return wards.Select(w => w.Id).ToList();
    }

    private async Task<List<Service>> AddCatalogAsync(CancellationToken ct)
    {
        var categories = new Dictionary<string, ServiceCategory>(StringComparer.Ordinal);
        foreach (var item in Services.DistinctBy(s => s.CategoryEn))
        {
            var category = new ServiceCategory
            {
                NameEn = item.CategoryEn, NameNe = item.CategoryNe, IsActive = true, SortOrder = 900 + categories.Count,
            };
            categories[item.CategoryEn] = category;
            db.Set<ServiceCategory>().Add(category);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var services = Services.Select((item, index) => new Service
        {
            CategoryId = categories[item.CategoryEn].Id,
            NameEn = item.NameEn,
            NameNe = item.NameNe,
            DescriptionEn = "Sample service for trying the app. Not a real offer.",
            BookingMode = item.Mode,
            PriceBasis = item.Basis,
            MinPrice = item.MinPrice,
            MaxPrice = item.MaxPrice,
            MinHours = item.MinHours,
            SortOrder = index,
            IsActive = true,
        }).ToList();
        db.Set<Service>().AddRange(services);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return services;
    }

    /// <summary>
    /// An approved, ID-checked, on-duty worker who offers every sample service in every sample ward, 08:00–18:00
    /// every day. Each rate sits inside the service's allowed range, a set share of the way from min to max.
    /// </summary>
    private async Task AddWorkerAsync(SampleWorker sample, List<int> wardIds, List<Service> services,
        CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var user = new User { PhoneNumber = sample.Phone, FullName = sample.DisplayName, Status = UserStatus.Active };
        db.Set<User>().Add(user);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await db.GrantRoleAsync(user.Id, RoleId.IndividualWorker, now, ct).ConfigureAwait(false);

        db.Set<WorkerProfile>().Add(new WorkerProfile
        {
            UserId = user.Id,
            LegalFullName = sample.DisplayName,
            DateOfBirth = new DateOnly(1990, 1, 1),
            AddressText = "Sample address",
            EmergencyContactName = "Sample contact",
            EmergencyContactPhone = "+9779800000199",
            IdVerifiedAt = now,
        });
        var provider = new Provider
        {
            Type = ProviderType.Individual,
            OwnerUserId = user.Id,
            DisplayName = sample.DisplayName,
            Status = ProviderStatus.Approved,
            IsOnDuty = true,
            MemberSince = DateOnly.FromDateTime(now),
        };
        db.Set<Provider>().Add(provider);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        foreach (var service in services)
        {
            db.Set<ProviderService>().Add(new ProviderService
            {
                ProviderId = provider.Id, ServiceId = service.Id, Rate = RateFor(service, sample.PriceShare),
            });
        }

        db.Set<ProviderServiceArea>().AddRange(
            wardIds.Select(wardId => new ProviderServiceArea { ProviderId = provider.Id, WardId = wardId }));
        for (byte day = 0; day < 7; day++)
        {
            db.Set<AvailabilityRule>().Add(new AvailabilityRule
            {
                ProviderId = provider.Id, DayOfWeek = day, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(18, 0),
            });
        }

        db.Set<ProviderBadge>().Add(new ProviderBadge
        {
            ProviderId = provider.Id, Badge = BadgeType.IdVerified, GrantedAt = now,
        });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Quotation-only services carry no rate; others stay inside the service's min–max range.</summary>
    private static decimal? RateFor(Service service, decimal share)
    {
        if (service.BookingMode == BookingMode.Quotation || service.MinPrice is not { } min)
        {
            return null;
        }

        var max = service.MaxPrice ?? min;
        return Math.Round((min + ((max - min) * share)) / 10, MidpointRounding.AwayFromZero) * 10;
    }

    private sealed record SampleService(string CategoryEn, string CategoryNe, string NameEn, string NameNe,
        BookingMode Mode, PriceBasis? Basis, decimal? MinPrice, decimal? MaxPrice, int? MinHours);

    /// <summary>
    /// The individual-worker role lets a sample worker sign in to the provider side (first missing in step 5.1's data).
    /// </summary>
    private async Task<int> EnsureWorkerRolesAsync(CancellationToken ct)
    {
        var phones = Workers.Select(w => w.Phone).ToList();
        var userIds = await db.Set<User>()
            .Where(u => u.PhoneNumber != null && phones.Contains(u.PhoneNumber)).Select(u => u.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var withRole = await db.Set<UserRole>()
            .Where(r => userIds.Contains(r.UserId) && r.RoleId == RoleId.IndividualWorker && r.RevokedAt == null)
            .Select(r => r.UserId).ToListAsync(ct).ConfigureAwait(false);
        var missing = userIds.Except(withRole).ToList();
        var now = clock.UtcNow.UtcDateTime;
        foreach (var userId in missing)
        {
            await db.GrantRoleAsync(userId, RoleId.IndividualWorker, now, ct).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return missing.Count;
    }

    private sealed record SampleWorker(string DisplayName, string Phone, decimal PriceShare);

    /// <summary>The sample company's admin, a member who can take jobs and a member whose ID is not checked yet.</summary>
    public const string CompanyAdminPhone = "+9779800000111";
    public const string CompanyMemberPhone = "+9779800000112";
    public const string CompanyNewMemberPhone = "+9779800000113";

    /// <summary>
    /// An approved sample company (step 6.6) that offers only the cleaning service, in every sample ward, 08:00–18:00
    /// every day: admin "Ramesh", member "Bikash" (ID checked, on duty) and member "Sunita" (ID not checked yet).
    /// Cleaning only, so the tap-repair search the tests make still finds just the three sample workers.
    /// </summary>
    private async Task<bool> EnsureCompanyAsync(CancellationToken ct)
    {
        if (await db.Set<User>().AnyAsync(u => u.PhoneNumber == CompanyAdminPhone, ct).ConfigureAwait(false))
        {
            return false;
        }

        var cleaning = await db.Set<Service>()
            .FirstOrDefaultAsync(s => s.NameEn == "Home cleaning per hour (sample)", ct).ConfigureAwait(false);
        if (cleaning is null)
        {
            return false;
        }

        var wardIds = await db.Set<Ward>().Where(w => w.MunicipalityId == MunicipalityId).Select(w => w.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;

        var admin = await AddUserAsync(CompanyAdminPhone, "Ramesh K. (sample)", RoleId.CompanyAdmin, now, ct)
            .ConfigureAwait(false);
        var company = new Provider
        {
            Type = ProviderType.Company,
            OwnerUserId = admin.Id,
            DisplayName = "Sample Cleaners (sample)",
            Status = ProviderStatus.Approved,
            ApprovedAt = now,
            IsOnDuty = true,
            MemberSince = DateOnly.FromDateTime(now),
        };
        db.Set<Provider>().Add(company);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        db.Set<CompanyProfile>().Add(new CompanyProfile
        {
            ProviderId = company.Id,
            LegalName = "Sample Cleaners Pvt. Ltd. (sample)",
            TradeName = "Sample Cleaners (sample)",
            RegistrationNo = "SAMPLE-" + company.Id,
            PanVatNo = "SAMPLE-PAN-" + company.Id,
            OfficeAddressText = "Sample address",
            ContactPhone = CompanyAdminPhone,
            RepresentativeUserId = admin.Id,
            RepresentativeTitle = "Director",
        });
        db.Set<CompanyMember>().Add(new CompanyMember
        {
            CompanyProviderId = company.Id, UserId = admin.Id, MemberRole = MemberRole.CompanyAdmin, JoinedAt = now,
        });

        var bikash = await AddUserAsync(CompanyMemberPhone, "Bikash R. (sample)", RoleId.CompanyMember, now, ct)
            .ConfigureAwait(false);
        db.Set<WorkerProfile>().Add(new WorkerProfile
        {
            UserId = bikash.Id,
            LegalFullName = "Bikash R. (sample)",
            DateOfBirth = new DateOnly(1995, 1, 1),
            AddressText = "Sample address",
            EmergencyContactName = "Sample contact",
            EmergencyContactPhone = "+9779800000199",
            IdVerifiedAt = now,
        });
        db.Set<CompanyMember>().Add(new CompanyMember
        {
            CompanyProviderId = company.Id, UserId = bikash.Id, MemberRole = MemberRole.Member, JoinedAt = now,
            CanBeAssigned = true, IsOnDuty = true,
        });
        db.Set<ProviderApplication>().Add(new ProviderApplication
        {
            Type = ApplicationType.Member, ApplicantUserId = bikash.Id, CompanyProviderId = company.Id,
            Status = ApplicationStatus.Approved, SubmittedAt = now, ReviewedAt = now,
        });

        var sunita = await AddUserAsync(CompanyNewMemberPhone, "Sunita K. (sample)", RoleId.CompanyMember, now, ct)
            .ConfigureAwait(false);
        db.Set<CompanyMember>().Add(new CompanyMember
        {
            CompanyProviderId = company.Id, UserId = sunita.Id, MemberRole = MemberRole.Member, JoinedAt = now,
        });

        db.Set<ProviderService>().Add(new ProviderService
        {
            ProviderId = company.Id, ServiceId = cleaning.Id, Rate = RateFor(cleaning, 0.4m),
        });
        db.Set<ProviderServiceArea>().AddRange(
            wardIds.Select(wardId => new ProviderServiceArea { ProviderId = company.Id, WardId = wardId }));
        for (byte day = 0; day < 7; day++)
        {
            db.Set<AvailabilityRule>().Add(new AvailabilityRule
            {
                ProviderId = company.Id, DayOfWeek = day, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(18, 0),
            });
        }

        db.Set<ProviderBadge>().Add(new ProviderBadge
        {
            ProviderId = company.Id, Badge = BadgeType.BusinessVerified, GrantedAt = now,
        });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return true;
    }

    private async Task<User> AddUserAsync(string phone, string fullName, RoleId role, DateTime now, CancellationToken ct)
    {
        var user = new User { PhoneNumber = phone, FullName = fullName, Status = UserStatus.Active };
        db.Set<User>().Add(user);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await db.GrantRoleAsync(user.Id, RoleId.Customer, now, ct).ConfigureAwait(false);
        await db.GrantRoleAsync(user.Id, role, now, ct).ConfigureAwait(false);
        return user;
    }
}

/// <summary>What the sample-data command did.</summary>
public sealed record DevSampleDataResult(bool AlreadyPresent, int Wards, int Services, int Workers)
{
    /// <summary>Worker roles added to sample data that was already there.</summary>
    public int RolesAdded { get; init; }

    /// <summary>Whether the sample company was added in this run.</summary>
    public bool CompanyAdded { get; init; }
}
