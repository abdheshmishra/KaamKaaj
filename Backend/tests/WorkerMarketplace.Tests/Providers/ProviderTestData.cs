using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Geography;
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

            data = new ProviderTestData(9001, enabledWard.Id, secondWard.Id, disabledWard.Id,
                fixedPrice.PublicId, quotation.PublicId, inactive.PublicId);
        });
        return data!;
    }
}
