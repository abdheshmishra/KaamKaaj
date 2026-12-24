using WorkerMarketplace.Application.Operations;

namespace WorkerMarketplace.Tests.Unit;

/// <summary>Report export cells can't carry a spreadsheet formula (D-126).</summary>
public sealed class CsvCellTests
{
    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
    [InlineData("+977 98", "'+977 98")]
    [InlineData("-1+2", "'-1+2")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\t=1", "'\t=1")]
    [InlineData("\r=1", "\"'\r=1\"")]
    [InlineData("Hari T.", "Hari T.")]
    [InlineData("Kathmandu, Ward 4", "\"Kathmandu, Ward 4\"")]
    public void Text_that_could_run_as_a_formula_is_written_as_text(string value, string expected) =>
        Assert.Equal(expected, CsvCell.Format(value));

    [Fact]
    public void Numbers_keep_their_sign_and_are_written_invariantly()
    {
        Assert.Equal("-180", CsvCell.Format(-180m));
        Assert.Equal("1234.5", CsvCell.Format(1234.50m));
        Assert.Equal("", CsvCell.Format(null));
    }
}
