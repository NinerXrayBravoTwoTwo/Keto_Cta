using DataMiner;
using DataMiner.Store;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class StoreVisitAwareTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void GroupRuleNamesVisitsZeroAndOne()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var store = new MemoryResultStore();
        var run = new MiningRun(miner, store, purpose: null, app: "test", saved: false);
        var zeta = store.ReadGroups().Single(group => group.Declared?.Name == "Zeta");
        Assert.Equal([0, 1], zeta.Declared!.Visits);
        Assert.Equal(10, zeta.N);
        run.Finish();
    }

    [Fact]
    public void FitRecordsGroupSizeAndMissingValueExclusions()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var store = new MemoryResultStore();
        var run = new MiningRun(miner, store, purpose: null, app: "test", saved: false);
        const string title = "Qangio1 vs. Qangio0";
        run.RecordTitle(title, miner.GoldDust(title));

        var omega = store.ReadGroups().Single(group => group.Declared?.Name == "Omega");
        var fit = store.FitsForRun(run.Run.RunId).Single(item => item.GroupId == omega.GroupId && item.Title.StartsWith("Qangio", StringComparison.Ordinal));
        Assert.Equal(99, fit.NGroup);
        Assert.Equal(89, fit.NExcluded);
        Assert.Equal(10, fit.N);
        Assert.Equal(fit.NGroup - fit.NExcluded, fit.N);
    }
}
