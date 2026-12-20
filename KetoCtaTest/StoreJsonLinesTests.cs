using DataMiner.Store;

namespace KetoCtaTest;

public class StoreJsonLinesTests
{
    [Fact]
    public void JsonLinesRoundTripKeepsRunGroupAndFit()
    {
        var directory = Path.Combine(Path.GetTempPath(), "keto-store-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new JsonLinesResultStore(directory);
            var runId = StoreIds.NewRunId();
            store.AppendRun(new RunRecord
            {
                RunId = runId,
                CreatedAt = "2026-12-20T16:00:00Z",
                Status = "running",
                Purpose = "store test",
                DatasetId = "dataset"
            });
            store.AppendGroup(new GroupRecord
            {
                GroupId = "group",
                DatasetId = "dataset",
                N = 2,
                MemberIds = ["3", "17"],
                Declared = new GroupDeclaration { Name = "Zeta", Rule = "TPS or CAC fell" }
            });
            store.AppendFit(new FitRecord
            {
                FitId = "fit",
                RunId = runId,
                TitleId = "title",
                Title = "Cac1 vs. Cac0",
                GroupId = "group",
                Status = "ok",
                NRaw = 2,
                N = 2,
                Slope = 1.25,
                SlopeP = null
            });

            var again = new JsonLinesResultStore(directory);
            Assert.Equal(runId, Assert.Single(again.ReadRuns()).RunId);
            Assert.Equal(["3", "17"], Assert.Single(again.ReadGroups()).MemberIds);
            var fit = Assert.Single(again.FitsForRun(runId));
            Assert.Equal(1.25, fit.Slope);
            Assert.Null(fit.SlopeP);
            Assert.Single(again.FitsForTitle("title"));

            var fitLine = File.ReadAllLines(Path.Combine(directory, "fits.jsonl")).Single();
            Assert.DoesNotContain("NaN", fitLine);
            Assert.Contains("\"slope\":1.25", fitLine);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MemoryStoreKeepsExploratoryFits()
    {
        var store = new MemoryResultStore();
        store.AppendFit(new FitRecord
        {
            FitId = "fit",
            RunId = "run",
            TitleId = "title",
            Title = "Cac1 vs. Cac0",
            GroupId = "group",
            Status = "ok"
        });
        Assert.Single(store.FitsForTitle("title"));
    }
}
