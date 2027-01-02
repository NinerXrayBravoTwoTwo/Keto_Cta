using System.Text.Json;
using DataMiner;
using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class StackedSeriesTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    private static readonly Lazy<GoldMiner> Miner = new(() => new GoldMiner(Quant, Qangio));

    // Ln(Cac) / Ln(Ncpv) are ln(|value| + 1). Ln(Cac1+1) is rejected because
    // the +1 is already part of Ln.
    private const string OverNcpv1 = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv1)";
    private const string OverNcpv0 = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv0)";

    [Fact]
    public void ParseReadsLevelsPairConfidenceAndOptionalZ()
    {
        var request = StackedSeries.Parse(new Dictionary<string, string?>
        {
            ["title1"] = OverNcpv1,
            ["set1"] = "Beta",
            ["label1"] = "visit ratio 1",
            ["z1"] = "0",
            ["title2"] = "  " + OverNcpv0 + "  ",
            ["set2"] = "beta",
            ["pair"] = "TRUE",
            ["conf"] = "0.9"
        });

        Assert.Equal(2, request.Levels.Count);
        Assert.Equal(OverNcpv1, request.Levels[0].Title);
        Assert.Equal("Beta", request.Levels[0].Set);
        Assert.Equal("visit ratio 1", request.Levels[0].Label);
        Assert.Equal(0, request.Levels[0].Z);
        Assert.Equal(OverNcpv0, request.Levels[1].Title.Trim());
        Assert.True(request.Pair);
        Assert.Equal(0.9, request.Confidence);
    }

    [Fact]
    public void ParseDefaultsPairOffAndConfidenceTo095()
    {
        var request = StackedSeries.Parse(new Dictionary<string, string?>
        {
            ["title1"] = OverNcpv1,
            ["set1"] = "Beta",
            ["title2"] = OverNcpv0,
            ["set2"] = "Beta"
        });

        Assert.False(request.Pair);
        Assert.Equal(0.95, request.Confidence);
        Assert.Null(request.Levels[0].Z);
        Assert.Null(request.Levels[0].Label);
    }

    [Theory]
    [InlineData("title1", "only one")]
    public void OneLevelIsRefused(string key, string value)
    {
        var error = Assert.Throws<ArgumentException>(() => StackedSeries.Parse(new Dictionary<string, string?>
        {
            [key] = value,
            ["set1"] = "Beta"
        }));
        Assert.Contains("at least two", error.Message);
    }

    [Fact]
    public void AGapInLevelNumbersIsRefused()
    {
        var error = Assert.Throws<ArgumentException>(() => StackedSeries.Parse(new Dictionary<string, string?>
        {
            ["title1"] = OverNcpv1,
            ["set1"] = "Beta",
            ["title3"] = OverNcpv0,
            ["set3"] = "Beta"
        }));
        Assert.Contains("Missing level 2", error.Message);
    }

    [Fact]
    public void ALevelWithoutASetIsRefused()
    {
        var error = Assert.Throws<ArgumentException>(() => StackedSeries.Parse(new Dictionary<string, string?>
        {
            ["title1"] = OverNcpv1,
            ["set1"] = "Beta",
            ["title2"] = OverNcpv0
        }));
        Assert.Contains("Level 2 needs a set", error.Message);
    }

    [Fact]
    public void BadPairAndConfidenceAreRefused()
    {
        var pair = Assert.Throws<ArgumentException>(() => StackedSeries.Parse(Query(pair: "maybe")));
        var confidence = Assert.Throws<ArgumentException>(() => StackedSeries.Parse(Query(conf: "1.2")));
        Assert.Contains("pair", pair.Message);
        Assert.Contains("between 0 and 1", confidence.Message);
    }

    [Fact]
    public void PairingWritesDisplacementsAndUnpairedFitKeepsIdsAndLeaves()
    {
        var paired = JsonDocument.Parse(StackedSeries.FromQuery(Miner.Value, Query(pair: "true")));
        var loose = JsonDocument.Parse(StackedSeries.FromQuery(Miner.Value, Query(pair: "false")));

        Assert.Equal(1, paired.RootElement.GetProperty("schemaVersion").GetInt32());
        var levels = paired.RootElement.GetProperty("levels");
        Assert.Equal(2, levels.GetArrayLength());
        Assert.Equal(1, levels[0].GetProperty("z").GetDouble());
        Assert.Equal(2, levels[1].GetProperty("z").GetDouble());
        Assert.Equal(OverNcpv1, levels[0].GetProperty("label").GetString());
        Assert.Equal(50, levels[0].GetProperty("line").GetArrayLength());
        Assert.True(levels[0].GetProperty("n").GetInt32() >= 3);
        Assert.True(levels[0].GetProperty("slope").GetDouble() is double slope && double.IsFinite(slope));
        Assert.Contains(levels[0].GetProperty("points").EnumerateArray(), point => point.GetProperty("id").GetString() is { Length: > 0 });
        Assert.NotEmpty(paired.RootElement.GetProperty("displacements").EnumerateArray());

        var ids = levels[0].GetProperty("points").EnumerateArray()
            .Select(point => point.GetProperty("id").GetString())
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet();
        var other = levels[1].GetProperty("points").EnumerateArray()
            .Select(point => point.GetProperty("id").GetString())
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet();
        var overlap = ids.Intersect(other).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var displaced = paired.RootElement.GetProperty("displacements").EnumerateArray()
            .Select(row => row.GetProperty("id").GetString())
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(overlap, displaced);

        Assert.Empty(loose.RootElement.GetProperty("displacements").EnumerateArray());
        Assert.Empty(loose.RootElement.GetProperty("unpairedCounts").EnumerateArray());
        Assert.All(loose.RootElement.GetProperty("levels")[0].GetProperty("points").EnumerateArray(), point =>
        {
            Assert.False(string.IsNullOrEmpty(point.GetProperty("id").GetString()));
            Assert.Contains(point.GetProperty("set").GetString(), LeafMembership.Priority);
        });
    }

    [Fact]
    public void CustomZIsSortedAndSharedYLabelIsKept()
    {
        var query = Query(pair: "true");
        query["z1"] = "2.5";
        query["z2"] = "0.5";
        query["label2"] = "ncpv0";
        using var json = JsonDocument.Parse(StackedSeries.FromQuery(Miner.Value, query));
        var levels = json.RootElement.GetProperty("levels");
        Assert.Equal(0.5, levels[0].GetProperty("z").GetDouble());
        Assert.Equal("ncpv0", levels[0].GetProperty("label").GetString());
        Assert.Equal(2.5, levels[1].GetProperty("z").GetDouble());
        Assert.Equal("Ln(Cac1)", json.RootElement.GetProperty("axes").GetProperty("yLabel").GetString());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("axes").GetProperty("xLabel").ValueKind);
    }

    [Fact]
    public void BadTitleUnknownSetAndLiteralPlusAreRefused()
    {
        var badTitle = Assert.Throws<ArgumentException>(() =>
            StackedSeries.FromQuery(Miner.Value, Query(title1: "not a title")));
        var plus = Assert.Throws<ArgumentException>(() =>
            StackedSeries.FromQuery(Miner.Value, Query(title1: "Ln(Cac1+1) vs. Ln(Cac0+1)/Ln(Ncpv1+1)")));
        var unknown = Assert.Throws<ArgumentException>(() =>
            StackedSeries.FromQuery(Miner.Value, Query(set1: "Nope")));

        Assert.Contains("Level 1", badTitle.Message);
        Assert.Contains("constant added directly inside Ln", plus.Message);
        Assert.Contains("Unknown set", unknown.Message);
    }

    [Fact]
    public void StackedJsonIncludesResidualSeRmseAndAdjustedRSquared()
    {
        using var json = JsonDocument.Parse(StackedSeries.FromQuery(Miner.Value, Query(pair: "true")));
        var levels = json.RootElement.GetProperty("levels");
        Assert.Equal(2, levels.GetArrayLength());
        foreach (var level in levels.EnumerateArray())
        {
            Assert.True(level.GetProperty("n").GetInt32() > 2);
            Assert.Equal(JsonValueKind.Number, level.GetProperty("residualStandardError").ValueKind);
            Assert.Equal(JsonValueKind.Number, level.GetProperty("rootMeanSquareError").ValueKind);
            Assert.Equal(JsonValueKind.Number, level.GetProperty("adjustedRSquared").ValueKind);
            Assert.True(double.IsFinite(level.GetProperty("residualStandardError").GetDouble()));
            Assert.True(double.IsFinite(level.GetProperty("rootMeanSquareError").GetDouble()));
            Assert.True(double.IsFinite(level.GetProperty("adjustedRSquared").GetDouble()));
        }
    }

    [Fact]
    public void SameSubjectsOnDifferentSetsCountAsUnpaired()
    {
        var query = Query(pair: "true");
        query["set2"] = "Zeta";
        using var json = JsonDocument.Parse(StackedSeries.FromQuery(Miner.Value, query));
        Assert.Empty(json.RootElement.GetProperty("displacements").EnumerateArray());
        var unpaired = json.RootElement.GetProperty("unpairedCounts");
        Assert.Equal(1, unpaired.GetArrayLength());
        Assert.True(unpaired[0].GetProperty("unpairedFrom").GetInt32() > 0);
        Assert.True(unpaired[0].GetProperty("unpairedTo").GetInt32() > 0);
    }

    private static Dictionary<string, string?> Query(
        string? title1 = null,
        string? set1 = null,
        string? pair = null,
        string? conf = null) => new()
    {
        ["title1"] = title1 ?? OverNcpv1,
        ["set1"] = set1 ?? "Beta",
        ["title2"] = OverNcpv0,
        ["set2"] = "Beta",
        ["pair"] = pair,
        ["conf"] = conf
    };
}
