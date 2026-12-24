using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Providers;

/// <summary>
/// Sample areas and catalog items created inside the test transaction, because the real ward list is not loaded
/// yet. Ids are in the 9xxx range so they can never meet real reference data.
/// </summary>
public sealed record ProviderTestData(short DistrictId, int EnabledWard, int SecondWard, int DisabledWard,
    Guid FixedService, Guid QuotationService, Guid InactiveService)
{
    public static async Task<ProviderTestData> CreateAsync(AuthApiFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ProviderTestData? data = null;
        await factory.WithDbAsync(async db =>
        {
            var areas = await AreasAsync(db);

            var category = new ServiceCategory
            {
                NameEn = "Test trade " + Guid.NewGuid().ToString("N")[..6],
                NameNe = "परीक्षण",
                IsActive = true,
                SortOrder = 99,
            };
            db.Add(category);
            await db.SaveChangesAsync();

            var fixedPrice = new Service
            {
                CategoryId = category.Id,
                NameEn = "Tap repair (test)",
                NameNe = "धारा",
                BookingMode = BookingMode.Both,
                PriceBasis = PriceBasis.Fixed,
                MinPrice = 400,
                MaxPrice = 900,
                IsActive = true,
            };
            var quotation = new Service
            {
                CategoryId = category.Id,
                NameEn = "Bathroom refit (test)",
                NameNe = "बाथरुम",
                BookingMode = BookingMode.Quotation,
                IsActive = true,
            };
            var inactive = new Service
            {
                CategoryId = category.Id,
                NameEn = "Old service (test)",
                BookingMode = BookingMode.Quotation,
                IsActive = false,
            };
            db.AddRange(fixedPrice, quotation, inactive);
            await db.SaveChangesAsync();

            data = new ProviderTestData(9001, areas.Enabled, areas.Second, areas.Disabled,
                fixedPrice.PublicId, quotation.PublicId, inactive.PublicId);
        });
        return data!;
    }

    /// <summary>
    /// The three test wards in "Test Metro". A committed race database (WM_RACE_DB) keeps them from an earlier run, so
    /// they are reused when present.
    /// </summary>
    private static async Task<(int Enabled, int Second, int Disabled)> AreasAsync(AppDbContext db)
    {
        var existing = await db.Set<Ward>().Where(w => w.MunicipalityId == 90001).OrderBy(w => w.WardNo).ToListAsync();
        if (existing.Count == 3)
        {
            return (existing[0].Id, existing[1].Id, existing[2].Id);
        }

        db.Add(new Province { Id = 901, NameEn = "Test Province", NameNe = "परीक्षण प्रदेश" });
        db.Add(new District { Id = 9001, ProvinceId = 901, NameEn = "Test District", NameNe = "परीक्षण जिल्ला" });
        db.Add(new Municipality
        {
            Id = 90001,
            DistrictId = 9001,
            NameEn = "Test Metro",
            NameNe = "परीक्षण महानगर",
            Type = MunicipalityType.Metropolitan,
        });
        var enabledWard = new Ward { MunicipalityId = 90001, WardNo = 1, IsEnabled = true };
        var secondWard = new Ward { MunicipalityId = 90001, WardNo = 2, IsEnabled = true };
        var disabledWard = new Ward { MunicipalityId = 90001, WardNo = 3, IsEnabled = false };
        db.AddRange(enabledWard, secondWard, disabledWard);
        await db.SaveChangesAsync();
        return (enabledWard.Id, secondWard.Id, disabledWard.Id);
    }
}
