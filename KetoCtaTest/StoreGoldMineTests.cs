using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class StoreGoldMineTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void SavedWebRunRequiresPurposeAndCanBeReadBack()
    {
        var directory = Path.Combine(Path.GetTempPath(), "keto-goldmine-store-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var session = new BackgroundMinerSession(Quant, Qangio, maxTitles: 50, storePath: directory);
            var missing = Assert.Throws<ArgumentException>(() => session.Start(purpose: "", save: true));
            Assert.Contains("purpose", missing.Message, StringComparison.OrdinalIgnoreCase);

            session.Start("goldmine store test", save: true);
            session.Enqueue(["Cac1 vs. Cac0"]);
            WaitUntil(session, status => status.Dusts > 0);
            session.Stop();

            var run = Assert.Single(session.Runs(), item => item.Purpose == "goldmine store test");
            Assert.Equal("finished", run.Status);
            var fits = session.FitsForRun(run.RunId);
            Assert.Equal(8, fits.Count);
            Assert.Equal(8, session.FitsForTitle("Cac1 vs. Cac0").Count);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static void WaitUntil(BackgroundMinerSession session, Func<MinerStatus, bool> done)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            if (done(session.Status()))
                return;
            Thread.Sleep(40);
        }

        Assert.Fail("Timed out waiting for the miner.");
    }
}
