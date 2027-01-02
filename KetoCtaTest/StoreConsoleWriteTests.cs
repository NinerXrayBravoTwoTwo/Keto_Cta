using DataMiner;
using DataMiner.Store;
using Keto_Cta;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class StoreConsoleWriteTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void SavedRunWritesEverySetAndKeepsAPValueOfZeroOrHigh()
    {
        var directory = Path.Combine(Path.GetTempPath(), "keto-console-store-" + Guid.NewGuid().ToString("N"));
        try
        {
            var miner = new GoldMiner(Quant, Qangio);
            var store = new JsonLinesResultStore(directory);
            var run = new MiningRun(miner, store, "console store test", "console", saved: true);
            run.RecordTitle("Cac1 vs. Cac0", miner.GoldDust("Cac1 vs. Cac0"));
            run.RecordTitle("not a title", []);
            run.Finish();

            Assert.Equal(8, store.ReadGroups().Select(group => group.GroupId).Distinct().Count());
            var fits = store.FitsForRun(run.Run.RunId);
            Assert.Equal(16, fits.Count);
            Assert.Contains(fits, fit => fit.Status == "ok" && fit.Linearized?.SlopeP is not null);
            Assert.Contains(fits, fit => fit.Status == "error");
            Assert.Equal("finished", store.ReadRuns().Last().Status);
            Assert.False(File.Exists("processed_dust.csv"));
            Assert.False(File.Exists("processed_strings.csv"));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SavedRunRequiresAPurpose()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var error = Assert.Throws<ArgumentException>(() =>
            new MiningRun(miner, new MemoryResultStore(), "  ", "console", saved: true));
        Assert.Contains("purpose", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
