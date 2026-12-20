using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DataMiner.TitleGrammar;

namespace DataMiner.Store;

/// <summary>
/// Store keys. File hashes normalize CRLF to LF so a Windows checkout matches Linux.
/// </summary>
public static class StoreIds
{
    public const string GroupVersionTag = "keto-group/v1";
    public const string FitVersionTag = "keto-fit/v1";

    public static string TitleId(string title)
    {
        var parsed = TitleLanguage.Parse(title);
        return parsed.TitleId;
    }

    public static string FileSha256(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Sha256Hex(NormalizeCrlfToLf(File.ReadAllBytes(path)));
    }

    public static string FileSha256(ReadOnlySpan<byte> bytes)
        => Sha256Hex(NormalizeCrlfToLf(bytes));

    /// <summary>
    /// SHA-256 over the quant file hash, a newline, and the QAngio file hash.
    /// </summary>
    public static string DatasetId(string quantSha256, string qangioSha256)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(quantSha256);
        qangioSha256 ??= "";
        return Sha256Hex(Encoding.UTF8.GetBytes(quantSha256.ToLowerInvariant() + "\n" + qangioSha256.ToLowerInvariant()));
    }

    public static string DatasetIdFromFiles(string quantPath, string? qangioPath)
    {
        var quant = FileSha256(quantPath);
        var qangio = string.IsNullOrWhiteSpace(qangioPath) || !File.Exists(qangioPath)
            ? FileSha256(ReadOnlySpan<byte>.Empty)
            : FileSha256(qangioPath);
        return DatasetId(quant, qangio);
    }

    public static string GroupId(string datasetId, IEnumerable<string> memberIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(datasetId);
        ArgumentNullException.ThrowIfNull(memberIds);
        var sorted = memberIds
            .Select(id => id.Trim())
            .Where(id => id.Length > 0)
            .OrderBy(id => int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue)
            .ThenBy(id => id, StringComparer.Ordinal)
            .ToArray();
        var payload = GroupVersionTag + "\n" + datasetId.ToLowerInvariant() + "\n" + string.Join(",", sorted);
        return First128(payload);
    }

    public static string FitId(string titleId, string groupId, string runId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);
        var payload = FitVersionTag + "\n"
                      + titleId.ToLowerInvariant() + "\n"
                      + groupId.ToLowerInvariant() + "\n"
                      + runId.ToLowerInvariant();
        return First128(payload);
    }

    public static string NewRunId() => Guid.CreateVersion7().ToString();

    public static byte[] NormalizeCrlfToLf(ReadOnlySpan<byte> bytes)
    {
        var pairs = 0;
        for (var i = 0; i < bytes.Length - 1; i++)
        {
            if (bytes[i] == (byte)'\r' && bytes[i + 1] == (byte)'\n')
                pairs++;
        }

        if (pairs == 0)
            return bytes.ToArray();

        var normalized = new byte[bytes.Length - pairs];
        var written = 0;
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == (byte)'\r' && i + 1 < bytes.Length && bytes[i + 1] == (byte)'\n')
                continue;
            normalized[written++] = bytes[i];
        }

        return normalized;
    }

    private static string First128(string payload)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash.AsSpan(0, 16)).ToLowerInvariant();
    }

    private static string Sha256Hex(ReadOnlySpan<byte> bytes)
        => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
