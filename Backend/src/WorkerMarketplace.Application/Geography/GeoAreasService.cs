using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Geography.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Application.Geography;

/// <summary>
/// The area picker: provinces → districts → municipalities → wards. By default only wards open for service (and the
/// areas that contain one) are listed; a home address may be anywhere, so it asks for all.
/// </summary>
public sealed class GeoAreasService(IAppDbContext db)
{
    public async Task<GeoAreaList> ListAsync(GeoLevel level, int? parentId, bool enabledOnly, string language,
        CancellationToken ct)
    {
        var items = level switch
        {
            GeoLevel.Province => await ProvincesAsync(enabledOnly, language, ct).ConfigureAwait(false),
            GeoLevel.District => await DistrictsAsync(parentId!.Value, enabledOnly, language, ct).ConfigureAwait(false),
            GeoLevel.Municipality => await MunicipalitiesAsync(parentId!.Value, enabledOnly, language, ct)
                .ConfigureAwait(false),
            _ => await WardsAsync(parentId!.Value, enabledOnly, language, ct).ConfigureAwait(false),
        };
        return new GeoAreaList(level, level == GeoLevel.Province ? null : parentId, items);
    }

    private async Task<List<GeoAreaItem>> ProvincesAsync(bool enabledOnly, string language, CancellationToken ct)
    {
        var enabledIn = await (from ward in db.Set<Ward>()
                               join municipality in db.Set<Municipality>() on ward.MunicipalityId equals municipality.Id
                               join district in db.Set<District>() on municipality.DistrictId equals district.Id
                               where ward.IsEnabled
                               select (int)district.ProvinceId).Distinct().ToListAsync(ct).ConfigureAwait(false);
        var provinces = await db.Set<Province>().AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct)
            .ConfigureAwait(false);
        return provinces
            .Select(p => new GeoAreaItem(p.Id, LocalText.Pick(language, p.NameEn, p.NameNe)!, p.NameEn)
            {
                HasEnabledWards = enabledIn.Contains(p.Id),
            })
            .Where(item => !enabledOnly || item.HasEnabledWards == true)
            .ToList();
    }

    private async Task<List<GeoAreaItem>> DistrictsAsync(int provinceId, bool enabledOnly, string language,
        CancellationToken ct)
    {
        await EnsureExistsAsync(db.Set<Province>().AnyAsync(p => p.Id == provinceId, ct)).ConfigureAwait(false);
        var enabledIn = await (from ward in db.Set<Ward>()
                               join municipality in db.Set<Municipality>() on ward.MunicipalityId equals municipality.Id
                               where ward.IsEnabled
                               select (int)municipality.DistrictId).Distinct().ToListAsync(ct).ConfigureAwait(false);
        var districts = await db.Set<District>().AsNoTracking().Where(d => d.ProvinceId == provinceId)
            .OrderBy(d => d.NameEn).ToListAsync(ct).ConfigureAwait(false);
        return districts
            .Select(d => new GeoAreaItem(d.Id, LocalText.Pick(language, d.NameEn, d.NameNe)!, d.NameEn)
            {
                HasEnabledWards = enabledIn.Contains(d.Id),
            })
            .Where(item => !enabledOnly || item.HasEnabledWards == true)
            .ToList();
    }

    private async Task<List<GeoAreaItem>> MunicipalitiesAsync(int districtId, bool enabledOnly, string language,
        CancellationToken ct)
    {
        await EnsureExistsAsync(db.Set<District>().AnyAsync(d => d.Id == districtId, ct)).ConfigureAwait(false);
        var enabledIn = await db.Set<Ward>().Where(w => w.IsEnabled).Select(w => w.MunicipalityId).Distinct()
            .ToListAsync(ct).ConfigureAwait(false);
        var municipalities = await db.Set<Municipality>().AsNoTracking().Where(m => m.DistrictId == districtId)
            .OrderBy(m => m.NameEn).ToListAsync(ct).ConfigureAwait(false);
        return municipalities
            .Select(m => new GeoAreaItem(m.Id, LocalText.Pick(language, m.NameEn, m.NameNe)!, m.NameEn)
            {
                Type = m.Type,
                HasEnabledWards = enabledIn.Contains(m.Id),
            })
            .Where(item => !enabledOnly || item.HasEnabledWards == true)
            .ToList();
    }

    private async Task<List<GeoAreaItem>> WardsAsync(int municipalityId, bool enabledOnly, string language,
        CancellationToken ct)
    {
        await EnsureExistsAsync(db.Set<Municipality>().AnyAsync(m => m.Id == municipalityId, ct))
            .ConfigureAwait(false);
        var wards = await db.Set<Ward>().AsNoTracking()
            .Where(w => w.MunicipalityId == municipalityId && (!enabledOnly || w.IsEnabled))
            .OrderBy(w => w.WardNo).ToListAsync(ct).ConfigureAwait(false);
        return wards
            .Select(w => new GeoAreaItem(w.Id, WardName(w.WardNo, language), WardName(w.WardNo, "en"))
            {
                WardNo = w.WardNo,
                IsEnabled = w.IsEnabled,
            })
            .ToList();
    }

    /// <summary>"Ward 3", or "वडा ३" in Nepali (with Devanagari digits).</summary>
    private static string WardName(int wardNo, string language)
    {
        if (language != "ne")
        {
            return "Ward " + wardNo.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var digits = wardNo.ToString(System.Globalization.CultureInfo.InvariantCulture)
            .Select(digit => (char)('०' + (digit - '0')));
        return "वडा " + new string(digits.ToArray());
    }

    private static async Task EnsureExistsAsync(Task<bool> parentExists)
    {
        if (!await parentExists.ConfigureAwait(false))
        {
            throw AppException.NotFound();
        }
    }
}
