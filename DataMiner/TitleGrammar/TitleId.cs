using System.Security.Cryptography;
using System.Text;

namespace DataMiner.TitleGrammar;

public static class TitleId
{
    public const string VersionTag = "keto-title/v2";

    /// <summary>
    /// First 128 bits of SHA-256 over "keto-title/v2", a newline, the lowercase
    /// canonical dependent, a newline, and the lowercase canonical regressor, in hex.
    /// </summary>
    public static string Compute(string canonicalDependent, string canonicalRegressor)
    {
        ArgumentNullException.ThrowIfNull(canonicalDependent);
        ArgumentNullException.ThrowIfNull(canonicalRegressor);

        var payload = VersionTag + "\n"
                      + canonicalDependent.ToLowerInvariant() + "\n"
                      + canonicalRegressor.ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash.AsSpan(0, 16)).ToLowerInvariant();
    }
}
