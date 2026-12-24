using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Geography;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Discovery;

/// <summary>Reading the owner's area file (D-130, KI-009). No database needed.</summary>
public sealed class AreaFileTests
{
    private const string Line = "3,Bagmati Province,बागमती प्रदेश,301,Kathmandu,काठमाडौं,30101,Kathmandu Metropolitan City,काठमाडौं महानगरपालिका,Metropolitan,32";

    [Fact]
    public void A_good_file_is_read_and_comments_are_skipped()
    {
        var rows = AreaImport.Parse(["# a note", AreaImport.Header, "", Line]);

        var row = Assert.Single(rows);
        Assert.Equal(30101, row.MunicipalityId);
        Assert.Equal(MunicipalityType.Metropolitan, row.Type);
        Assert.Equal(32, row.WardCount);
        Assert.Equal("काठमाडौं", row.DistrictNe);
    }

    [Theory]
    [InlineData("3,Bagmati Province,बागमती प्रदेश,301,Kathmandu,काठमाडौं,30101,Kathmandu,काठमाडौं,Metropolitan", "expected 11 values")]
    [InlineData("3,Bagmati Province,बागमती प्रदेश,301,Kathmandu,,30101,Kathmandu,काठमाडौं,Metropolitan,32", "every name")]
    [InlineData("3,Bagmati Province,बागमती प्रदेश,301,Kathmandu,काठमाडौं,30101,Kathmandu,काठमाडौं,City,32", "municipality_type")]
    [InlineData("3,Bagmati Province,बागमती प्रदेश,301,Kathmandu,काठमाडौं,30101,Kathmandu,काठमाडौं,1,32", "municipality_type")]
    [InlineData("3,Bagmati Province,बागमती प्रदेश,301,Kathmandu,काठमाडौं,30101,Kathmandu,काठमाडौं,Metropolitan,0", "ward_count")]
    [InlineData("3,Bagmati Province,बागमती प्रदेश,301,Kathmandu,काठमाडौं,30101,Kathmandu,काठमाडौं,Metropolitan,41", "ward_count")]
    [InlineData("x,Bagmati Province,बागमती प्रदेश,301,Kathmandu,काठमाडौं,30101,Kathmandu,काठमाडौं,Metropolitan,32", "whole numbers")]
    [InlineData("3,\"Bagmati, Province\",बागमती,301,Kathmandu,काठमाडौं,30101,Kathmandu,काठमाडौं,Metropolitan,32", "quotes")]
    public void A_bad_line_is_named_and_nothing_is_read(string line, string message)
    {
        var error = Assert.Throws<FormatException>(() => AreaImport.Parse([AreaImport.Header, Line.Replace("30101", "30109", StringComparison.Ordinal), line]));

        Assert.Contains("line 3:", error.Message, StringComparison.Ordinal);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_wrong_header_an_empty_file_and_contradicting_lines_are_refused()
    {
        Assert.Contains("header", Assert.Throws<FormatException>(() => AreaImport.Parse(["id,name", Line])).Message,
            StringComparison.Ordinal);
        Assert.Contains("no areas", Assert.Throws<FormatException>(() => AreaImport.Parse([AreaImport.Header])).Message,
            StringComparison.Ordinal);
        var renamed = Line.Replace("30101", "30102", StringComparison.Ordinal).Replace(",Kathmandu,", ",Kathmandu District,", StringComparison.Ordinal);
        var error = Assert.Throws<FormatException>(() => AreaImport.Parse([AreaImport.Header, Line, renamed, Line]));
        Assert.Contains("district 301 has different names", error.Message, StringComparison.Ordinal);
        Assert.Contains("municipality 30101 is on more than one line", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_draft_Kathmandu_Valley_file_in_the_repository_is_readable()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "Database", "SeedData")))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        var rows = AreaImport.Parse(File.ReadAllLines(
            Path.Combine(folder.FullName, "Database", "SeedData", "areas-kathmandu-valley-DRAFT.csv")));

        Assert.Equal(21, rows.Count);
        Assert.Equal(3, rows.Select(r => r.DistrictId).Distinct().Count());
        Assert.Equal(247, rows.Sum(r => r.WardCount));
    }
}

/// <summary>Loading areas into the real SQL Server, rolled back (D-130).</summary>
[Collection(DatabaseCollection.Name)]
public sealed class AreaImportTests : IDisposable
{
    // Ids far away from the sample areas (801…) and the draft file (3, 301…).
    private const string Header = AreaImport.Header;
    private const string First = "32001,Test Province,परीक्षण प्रदेश,32002,Test District,परीक्षण जिल्ला,2000000001,Test City,परीक्षण शहर,Metropolitan,3";
    private const string Second = "32001,Test Province,परीक्षण प्रदेश,32002,Test District,परीक्षण जिल्ला,2000000002,Test Village,परीक्षण गाउँ,RuralMunicipality,2";

    private readonly AuthApiFactory _factory = new(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");

    public void Dispose() => _factory.Dispose();

    [DatabaseFact]
    public async Task Areas_are_added_switched_off_and_a_second_load_changes_nothing()
    {
        var rows = AreaImport.Parse([Header, First, Second]);

        var check = await ImportAsync(rows, save: false);
        Assert.False(check.Saved);
        Assert.Equal(0, await WardCountAsync());

        var first = await ImportAsync(rows, save: true);
        var again = await ImportAsync(rows, save: true);

        Assert.Equal(new AreaImportResult(1, 1, 2, 0, 5, true), first);
        Assert.Equal(new AreaImportResult(0, 0, 0, 0, 0, true), again);
        Assert.Equal(5, await WardCountAsync());
        Assert.Equal(0, await WardCountAsync(enabledOnly: true));
    }

    [DatabaseFact]
    public async Task More_wards_and_corrected_names_are_taken_but_nothing_is_removed_or_switched_off()
    {
        await ImportAsync(AreaImport.Parse([Header, First]), save: true);
        await _factory.WithDbAsync(db => db.Set<Ward>().Where(w => w.MunicipalityId == 2000000001 && w.WardNo == 1)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.IsEnabled, true)));

        var corrected = First.Replace("Test City", "Test Metro City", StringComparison.Ordinal)
            .Replace("Metropolitan,3", "Metropolitan,4", StringComparison.Ordinal);
        var result = await ImportAsync(AreaImport.Parse([Header, corrected]), save: true);
        var fewer = await ImportAsync(AreaImport.Parse([Header, First.Replace("Metropolitan,3", "Metropolitan,1", StringComparison.Ordinal)]), save: true);

        Assert.Equal(1, result.NamesUpdated);
        Assert.Equal(1, result.WardsAdded);
        Assert.Equal(0, fewer.WardsAdded);
        Assert.Equal(4, await WardCountAsync());
        Assert.Equal(1, await WardCountAsync(enabledOnly: true));
    }

    [DatabaseFact]
    public async Task A_district_is_never_moved_to_another_province()
    {
        await ImportAsync(AreaImport.Parse([Header, First]), save: true);
        var moved = First.Replace("32001,Test Province", "32003,Other Province", StringComparison.Ordinal);

        var error = await Assert.ThrowsAsync<FormatException>(() => ImportAsync(AreaImport.Parse([Header, moved]), save: true));

        Assert.Contains("already in province 32001", error.Message, StringComparison.Ordinal);
    }

    private async Task<AreaImportResult> ImportAsync(IReadOnlyList<AreaRow> rows, bool save)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AreaImport>().ImportAsync(rows, save, default);
    }

    private Task<int> WardCountAsync(bool enabledOnly = false) =>
        _factory.WithDbValueAsync(db => db.Set<Ward>().AsNoTracking()
            .CountAsync(w => (w.MunicipalityId == 2000000001 || w.MunicipalityId == 2000000002)
                             && (!enabledOnly || w.IsEnabled)));
}
