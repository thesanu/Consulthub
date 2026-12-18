using System.Security.Cryptography;
using System.Text;

namespace ConsultHub.Logic.Security;

/// <summary>
/// Have I Been Pwned "range" check (k-anonymity): only the first 5 characters of the SHA-1 hash ever leave the server,
/// the password itself is never sent. No API key is needed.
/// </summary>
public static class PwnedPasswords
{
    public static (string Prefix, string Suffix) HashParts(string password)
    {
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
        return (hash[..5], hash[5..]);
    }

    /// <summary>Reads the range response ("SUFFIX:COUNT" lines) and returns how often the suffix appears (0 = not found).</summary>
    public static int CountInRange(string responseBody, string suffix)
    {
        foreach (var raw in responseBody.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            if (!line[..colon].Equals(suffix, StringComparison.OrdinalIgnoreCase)) continue;
            return int.TryParse(line[(colon + 1)..], out var count) ? count : 0; // padded entries have count 0
        }
        return 0;
    }
}
