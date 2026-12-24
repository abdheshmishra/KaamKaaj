using System.Globalization;

namespace WorkerMarketplace.Application.Operations;

/// <summary>One CSV cell of a report export (FR-ADM-008).</summary>
public static class CsvCell
{
    /// <summary>
    /// Text that a spreadsheet would read as a formula (starting with = + - @, a tab or a carriage return) gets a
    /// leading apostrophe, so a name like "=HYPERLINK(…)" typed by a user shows as text and never runs (OWASP CSV
    /// injection, D-126). Cells with a comma, quote or line break are quoted. Numbers and dates are written invariantly.
    /// </summary>
    public static string Format(object? value)
    {
        var text = value switch
        {
            null => "",
            decimal d => d.ToString("0.##", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };

        if (text.Length > 0 && "=+-@\t\r".Contains(text[0], StringComparison.Ordinal) && value is string)
        {
            text = "'" + text;
        }

        return text.Contains(',', StringComparison.Ordinal) || text.Contains('"', StringComparison.Ordinal)
               || text.Contains('\n', StringComparison.Ordinal) || text.Contains('\r', StringComparison.Ordinal)
            ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : text;
    }
}
