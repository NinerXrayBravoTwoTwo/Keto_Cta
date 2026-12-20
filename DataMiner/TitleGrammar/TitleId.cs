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
        => Compute(canonicalDependent, canonicalRegressor, canonicalSuffix: "");

    /// <summary>
    /// Same hash as the two-side form when the suffix is empty, so a title with
    /// no modifier keeps its existing id. A non-linear fit appends the canonical
    /// suffix, so "Ncpv1 vs. Cac1" and "Ncpv1 vs. Cac1 | fit=exp" differ.
    /// </summary>
    public static string Compute(string canonicalDependent, string canonicalRegressor, string canonicalSuffix)
    {
        ArgumentNullException.ThrowIfNull(canonicalDependent);
        ArgumentNullException.ThrowIfNull(canonicalRegressor);
        canonicalSuffix ??= "";

        var payload = VersionTag + "\n"
                      + canonicalDependent.ToLowerInvariant() + "\n"
                      + canonicalRegressor.ToLowerInvariant();
        if (canonicalSuffix.Length > 0)
            payload += "\n" + canonicalSuffix.Trim().ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash.AsSpan(0, 16)).ToLowerInvariant();
    }
}
