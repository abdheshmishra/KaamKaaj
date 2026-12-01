using System.Text;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Nepal mobile numbers (API_CONTRACT §1): accepts <c>98XXXXXXXX</c>, <c>97XXXXXXXX</c>, <c>977…</c> or <c>+977…</c>,
/// with spaces/dashes and Devanagari digits; stores E.164 <c>+97798XXXXXXXX</c>.
/// </summary>
public static class PhoneNumber
{
    public static bool TryNormalise(string? input, out string e164)
    {
        e164 = "";
        if (string.IsNullOrWhiteSpace(input) || input.Length > 30)
        {
            return false;
        }

        var digits = new StringBuilder(input.Length);
        foreach (var c in input.Trim())
        {
            if (c is ' ' or '-' or '(' or ')')
            {
                continue;
            }

            if (c is >= '०' and <= '९') // Devanagari ० to ९
            {
                digits.Append((char)('0' + (c - '०')));
            }
            else if (char.IsAsciiDigit(c) || (c == '+' && digits.Length == 0))
            {
                digits.Append(c);
            }
            else
            {
                return false;
            }
        }

        var text = digits.ToString();
        if (text.StartsWith("+977", StringComparison.Ordinal))
        {
            text = text[4..];
        }
        else if (text.StartsWith("977", StringComparison.Ordinal) && text.Length == 13)
        {
            text = text[3..];
        }

        if (text.Length != 10 || !(text.StartsWith("97", StringComparison.Ordinal) || text.StartsWith("98", StringComparison.Ordinal))
            || !text.All(char.IsAsciiDigit))
        {
            return false;
        }

        e164 = "+977" + text;
        return true;
    }
}
