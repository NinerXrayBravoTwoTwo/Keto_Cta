using DataMiner;
using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class SameModelCheckTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void ScatterOverlaysRefuseDifferentFitModels()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var error = Assert.Throws<ArgumentException>(() => ScatterSeries.Compare(miner,
        [
            ("Cac1 vs. Cac0", "Omega"),
            ("Cac1 vs. Cac0 | fit=exp", "Alpha")
        ]));
        Assert.Contains("same fit model", error.Message);
    }

    [Fact]
    public void ScatterOverlaysAcceptTheSameCurveOnEverySeries()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var report = ScatterSeries.Compare(miner,
        [
            ("Cac1 vs. Cac0 | fit=exp", "Omega"),
            ("Cac1 vs. Cac0 | fit=exp", "Alpha")
        ]);
        Assert.Equal(2, report.SeriesCount);
        Assert.NotEmpty(report.Pairs);
    }

    [Fact]
    public void StackedLevelsRefuseDifferentFitModels()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var error = Assert.Throws<ArgumentException>(() => StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Cac1 vs. Cac0",
            ["set1"] = "Omega",
            ["title2"] = "Cac1 vs. Cac0 | fit=power",
            ["set2"] = "Alpha"
        }));
        Assert.Contains("same fit model", error.Message);
    }

    [Fact]
    public void StereoPairUsesTheStackedSameModelCheck()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var error = Assert.Throws<ArgumentException>(() => StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Ncpv1 vs. Ncpv0 | fit=log",
            ["set1"] = "Beta",
            ["title2"] = "Ncpv1 vs. Ncpv0 | fit=exp",
            ["set2"] = "Beta",
            ["pair"] = "true"
        }));
        Assert.Contains("same fit model", error.Message);
    }

    [Fact]
    public void StackedCurveLevelsFitWhenEveryLevelUsesTheSameModel()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var json = StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Cac1 vs. Cac0 | fit=exp",
            ["set1"] = "Omega",
            ["title2"] = "Cac1 vs. Cac0 | fit=exp",
            ["set2"] = "Alpha"
        });
        Assert.Contains("\"levels\"", json);
    }
}
