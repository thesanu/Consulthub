namespace ConsultHub.Logic.Security;

public static class PhoneNumbers
{
    /// <summary>
    /// Normalises to E.164. Ten-digit numbers starting 6-9 are treated as Indian mobiles (+91).
    /// Returns null when the number does not look valid.
    /// </summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var hasPlus = input.TrimStart().StartsWith('+');
        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0) return null;

        if (!hasPlus)
        {
            if (digits.Length == 11 && digits[0] == '0') digits = digits[1..];          // 09876543210
            if (digits.Length == 10 && "6789".Contains(digits[0])) return "+91" + digits;
            if (digits.Length == 12 && digits.StartsWith("91") && "6789".Contains(digits[2])) return "+" + digits;
            return null; // other countries must include +countrycode
        }

        if (digits.StartsWith("91")) return digits.Length == 12 && "6789".Contains(digits[2]) ? "+" + digits : null;
        return digits.Length is >= 8 and <= 15 ? "+" + digits : null;
    }

    /// <summary>MSG91 expects the number with country code and no plus sign.</summary>
    public static string ForMsg91(string e164) => e164.TrimStart('+');

    public static string Mask(string e164) => e164.Length <= 6 ? "******" : e164[..3] + new string('*', e164.Length - 6) + e164[^3..];
}
