using DataMiner;
using Keto_Cta;

namespace KetoCtaTest;

/// <summary>
/// Locks <see cref="Dust.Key"/> (and GoldDust set order) for a sample of
/// plain, Ln, rank, and curve-fit titles on every analysis set. Keys must
/// stay identical so stored mining runs still match after the GoldMiner split.
/// </summary>
[Trait("Category", "Integration")]
public class DustKeyGoldenTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaTest", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaTest", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void SampleTitlesKeepRecordedDustKeysAndGoldDustOrder()
    {
        var miner = new GoldMiner(ResolveQuant(), ResolveQangio());
        var golden = ReadGolden();
        var mismatches = new List<string>();

        foreach (var row in golden)
        {
            if (row.Set == "GoldDustOrder")
            {
                var actual = string.Join(",", miner.GoldDust(row.Title).Select(dust => dust.SetName));
                if (!string.Equals(actual, row.Key, StringComparison.Ordinal))
                    mismatches.Add($"GoldDust order for '{row.Title}': expected {row.Key}, got {actual}");
                continue;
            }

            var set = Enum.Parse<SetName>(row.Set);
            var dust = miner.AuDust(set, row.Title);
            var actualKey = dust is null ? "" : dust.Key.ToString();
            if (!string.Equals(actualKey, row.Key, StringComparison.Ordinal))
                mismatches.Add($"{row.Set} '{row.Title}': expected '{row.Key}', got '{actualKey}'");
        }

        Assert.True(mismatches.Count == 0, string.Join(Environment.NewLine, mismatches));
        Assert.Equal(153, golden.Count);
    }

    private static string ResolveQuant()
        => File.Exists(Quant)
            ? Quant
            : Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData",
                "keto-cta-quant-and-semi-quant.csv"));

    private static string ResolveQangio()
        => File.Exists(Qangio)
            ? Qangio
            : Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData",
                "keto-cta-qangio.csv"));

    private static List<(string Set, string Title, string Key)> ReadGolden()
    {
        var path = FindGolden();
        var rows = new List<(string Set, string Title, string Key)>();
        foreach (var line in File.ReadAllLines(path).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var parts = line.Split('\t');
            Assert.Equal(3, parts.Length);
            rows.Add((parts[0], parts[1], parts[2]));
        }

        return rows;
    }

    private static string FindGolden()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "KetoCtaTest", "TestData", "dust-key-golden.tsv");
                if (File.Exists(candidate))
                    return candidate;
                dir = dir.Parent;
            }
        }

        throw new FileNotFoundException("Could not find KetoCtaTest/TestData/dust-key-golden.tsv");
    }
}
