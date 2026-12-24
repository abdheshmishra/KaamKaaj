using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Application.Geography;

/// <summary>One line of an area file: a municipality, where it is, and how many wards it has.</summary>
public sealed record AreaRow(
    short ProvinceId, string ProvinceEn, string ProvinceNe,
    short DistrictId, string DistrictEn, string DistrictNe,
    int MunicipalityId, string MunicipalityEn, string MunicipalityNe, MunicipalityType Type,
    int WardCount);

/// <summary>What an import added or changed (or, when only checking, would add or change).</summary>
public sealed record AreaImportResult(
    int ProvincesAdded, int DistrictsAdded, int MunicipalitiesAdded, int NamesUpdated, int WardsAdded, bool Saved);

/// <summary>
/// Loads the ward list (KI-009, D-130) from the owner's area file. Adds what is missing and corrects names; never
/// removes or switches off anything. New wards start switched off: admins switch the pilot areas on (Areas page).
/// Running the same file again changes nothing.
/// </summary>
public sealed class AreaImport(IAppDbContext db)
{
    public const string Header =
        "province_id,province_en,province_ne,district_id,district_en,district_ne,"
        + "municipality_id,municipality_en,municipality_ne,municipality_type,ward_count";

    private const int MaxNameLength = 100;
    private const int MaxWards = 40;

    /// <summary>
    /// Reads the file's lines (first line the header; empty lines and lines starting with # are skipped).
    /// Throws <see cref="FormatException"/> naming every bad line, so nothing is half-loaded.
    /// </summary>
    public static IReadOnlyList<AreaRow> Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var rows = new List<AreaRow>();
        var errors = new List<string>();
        var lineNo = 0;
        var headerSeen = false;
        foreach (var raw in lines)
        {
            lineNo++;
            var line = raw.Trim().TrimStart('\uFEFF');
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (!headerSeen)
            {
                headerSeen = true;
                if (!string.Equals(line, Header, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"line {lineNo}: the first line must be the header: {Header}");
                }

                continue;
            }

            var problem = TryParseRow(line, out var row);
            if (problem is null)
            {
                rows.Add(row!);
            }
            else
            {
                errors.Add($"line {lineNo}: {problem}");
            }
        }

        errors.AddRange(CheckConsistent(rows));
        if (rows.Count == 0 && errors.Count == 0)
        {
            errors.Add("the file has no areas");
        }

        return errors.Count == 0
            ? rows
            : throw new FormatException("The area file has problems:" + Environment.NewLine + "- "
                                        + string.Join(Environment.NewLine + "- ", errors));
    }

    /// <summary>Adds and corrects areas. With <paramref name="save"/> false only counts what would change.</summary>
    public async Task<AreaImportResult> ImportAsync(IReadOnlyList<AreaRow> rows, bool save, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rows);
        int provincesAdded = 0, districtsAdded = 0, municipalitiesAdded = 0, namesUpdated = 0, wardsAdded = 0;

        foreach (var p in rows.DistinctBy(r => r.ProvinceId))
        {
            var province = await db.Set<Province>().FindAsync([p.ProvinceId], ct).ConfigureAwait(false);
            if (province is null)
            {
                db.Set<Province>().Add(new Province { Id = p.ProvinceId, NameEn = p.ProvinceEn, NameNe = p.ProvinceNe });
                provincesAdded++;
            }
            else if (province.NameEn != p.ProvinceEn || province.NameNe != p.ProvinceNe)
            {
                (province.NameEn, province.NameNe) = (p.ProvinceEn, p.ProvinceNe);
                namesUpdated++;
            }
        }

        foreach (var d in rows.DistinctBy(r => r.DistrictId))
        {
            var district = await db.Set<District>().FindAsync([d.DistrictId], ct).ConfigureAwait(false);
            if (district is null)
            {
                db.Set<District>().Add(new District
                {
                    Id = d.DistrictId, ProvinceId = d.ProvinceId, NameEn = d.DistrictEn, NameNe = d.DistrictNe,
                });
                districtsAdded++;
            }
            else if (district.ProvinceId != d.ProvinceId)
            {
                throw new FormatException(
                    $"District {d.DistrictId} ({district.NameEn}) is already in province {district.ProvinceId}, not {d.ProvinceId}.");
            }
            else if (district.NameEn != d.DistrictEn || district.NameNe != d.DistrictNe)
            {
                (district.NameEn, district.NameNe) = (d.DistrictEn, d.DistrictNe);
                namesUpdated++;
            }
        }

        foreach (var m in rows)
        {
            var municipality = await db.Set<Municipality>().FindAsync([m.MunicipalityId], ct).ConfigureAwait(false);
            if (municipality is null)
            {
                db.Set<Municipality>().Add(new Municipality
                {
                    Id = m.MunicipalityId, DistrictId = m.DistrictId, NameEn = m.MunicipalityEn,
                    NameNe = m.MunicipalityNe, Type = m.Type,
                });
                municipalitiesAdded++;
            }
            else if (municipality.DistrictId != m.DistrictId)
            {
                throw new FormatException(
                    $"Municipality {m.MunicipalityId} ({municipality.NameEn}) is already in district {municipality.DistrictId}, not {m.DistrictId}.");
            }
            else if (municipality.NameEn != m.MunicipalityEn || municipality.NameNe != m.MunicipalityNe
                     || municipality.Type != m.Type)
            {
                (municipality.NameEn, municipality.NameNe, municipality.Type) = (m.MunicipalityEn, m.MunicipalityNe, m.Type);
                namesUpdated++;
            }

            var existing = municipality is null
                ? []
                : await db.Set<Ward>().Where(w => w.MunicipalityId == m.MunicipalityId).Select(w => (int)w.WardNo)
                    .ToListAsync(ct).ConfigureAwait(false);
            var missing = Enumerable.Range(1, m.WardCount).Except(existing).ToList();
            db.Set<Ward>().AddRange(missing.Select(no =>
                new Ward { MunicipalityId = m.MunicipalityId, WardNo = (byte)no, IsEnabled = false }));
            wardsAdded += missing.Count;
        }

        if (save)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        else
        {
            db.ChangeTracker.Clear();
        }

        return new AreaImportResult(provincesAdded, districtsAdded, municipalitiesAdded, namesUpdated, wardsAdded, save);
    }

    private static string? TryParseRow(string line, out AreaRow? row)
    {
        row = null;
        if (line.Contains('"', StringComparison.Ordinal))
        {
            return "quotes are not allowed; names must not contain commas";
        }

        var cells = line.Split(',').Select(c => c.Trim()).ToArray();
        if (cells.Length != 11)
        {
            return $"expected 11 values, found {cells.Length}";
        }

        if (!short.TryParse(cells[0], NumberStyles.None, CultureInfo.InvariantCulture, out var provinceId) || provinceId <= 0
            || !short.TryParse(cells[3], NumberStyles.None, CultureInfo.InvariantCulture, out var districtId) || districtId <= 0
            || !int.TryParse(cells[6], NumberStyles.None, CultureInfo.InvariantCulture, out var municipalityId) || municipalityId <= 0)
        {
            return "province_id, district_id and municipality_id must be whole numbers above 0";
        }

        if (!Enum.TryParse<MunicipalityType>(cells[9], ignoreCase: true, out var type) || !Enum.IsDefined(type)
            || int.TryParse(cells[9], CultureInfo.InvariantCulture, out _))
        {
            return "municipality_type must be one of " + string.Join(", ", Enum.GetNames<MunicipalityType>());
        }

        if (!int.TryParse(cells[10], NumberStyles.None, CultureInfo.InvariantCulture, out var wardCount)
            || wardCount is < 1 or > MaxWards)
        {
            return $"ward_count must be between 1 and {MaxWards}";
        }

        int[] nameCells = [1, 2, 4, 5, 7, 8];
        if (nameCells.Any(i => cells[i].Length is 0 or > MaxNameLength))
        {
            return $"every name (English and Nepali) is needed, at most {MaxNameLength} characters";
        }

        row = new AreaRow(provinceId, cells[1], cells[2], districtId, cells[4], cells[5],
            municipalityId, cells[7], cells[8], type, wardCount);
        return null;
    }

    /// <summary>The same id must mean the same place on every line.</summary>
    private static IEnumerable<string> CheckConsistent(IReadOnlyList<AreaRow> rows)
    {
        foreach (var group in rows.GroupBy(r => r.ProvinceId)
                     .Where(g => g.Select(r => (r.ProvinceEn, r.ProvinceNe)).Distinct().Count() > 1))
        {
            yield return $"province {group.Key} has different names on different lines";
        }

        foreach (var group in rows.GroupBy(r => r.DistrictId)
                     .Where(g => g.Select(r => (r.DistrictEn, r.DistrictNe, r.ProvinceId)).Distinct().Count() > 1))
        {
            yield return $"district {group.Key} has different names or provinces on different lines";
        }

        foreach (var group in rows.GroupBy(r => r.MunicipalityId).Where(g => g.Count() > 1))
        {
            yield return $"municipality {group.Key} is on more than one line";
        }
    }
}
