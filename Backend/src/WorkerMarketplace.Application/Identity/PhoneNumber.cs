using System.Text;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Nepal mobile numbers: accepts <c>98XXXXXXXX</c>, <c>97XXXXXXXX</c>, <c>977…</c> or <c>+977…</c>,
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
        foreach (var character in input.Trim())
        {
            if (character is ' ' or '-' or '(' or ')')
            {
                continue;
            }

            if (character is >= '०' and <= '९') // Devanagari ० to ९
            {
                digits.Append((char)('0' + (character - '०')));
            }
            else if (char.IsAsciiDigit(character) || (character == '+' && digits.Length == 0))
            {
                digits.Append(character);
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

        var isMobilePrefix = text.StartsWith("97", StringComparison.Ordinal)
                             || text.StartsWith("98", StringComparison.Ordinal);
        if (text.Length != 10 || !isMobilePrefix || !text.All(char.IsAsciiDigit))
        {
            return false;
        }

        e164 = "+977" + text;
        return true;
    }
}
