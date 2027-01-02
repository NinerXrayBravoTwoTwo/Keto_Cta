using DataMiner;
using DataMiner.Store;
using LinearRegression;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class StoreModelOutputTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void CurveFitRecordUsesSchema2WithoutTopLevelSlope()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var store = new MemoryResultStore();
        var run = new MiningRun(miner, store, purpose: null, app: "test", saved: false);
        const string title = "Cac1 vs. Cac0 | fit=exp";
        run.RecordTitle(title, miner.GoldDust(title));

        var omega = store.ReadGroups().Single(group => group.Declared?.Name == "Omega");
        var fit = store.FitsForRun(run.Run.RunId).Single(item => item.GroupId == omega.GroupId && item.Status == "ok");
        Assert.Equal(2, fit.Schema);
        Assert.Equal("Cac1 vs. Cac0", fit.BaseTitle);
        Assert.Equal("exp", fit.Model);
        Assert.Equal("(x, ln y)", fit.Transform);
        Assert.Equal(["b", "m"], fit.Parameters.Select(parameter => parameter.Name).ToArray());
        Assert.NotNull(fit.Linearized?.Slope);

        var dust = miner.AuDust(Keto_Cta.SetName.Omega, title);
        Assert.NotNull(dust);
        Assert.Equal(dust!.Regression.CurveB, fit.Parameters.Single(parameter => parameter.Name == "b").Value);
        Assert.Equal(dust.Regression.CurveM, fit.Parameters.Single(parameter => parameter.Name == "m").Value);
        Assert.Equal(CurveFit.Exponential, dust.Regression.Curve);
    }
}
