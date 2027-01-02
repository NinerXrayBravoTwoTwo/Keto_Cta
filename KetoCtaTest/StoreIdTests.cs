using DataMiner.Store;
using DataMiner.TitleGrammar;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class StoreIdTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void DatasetFileHashesMatchTheRecordedLinuxDigests()
    {
        Assert.Equal("c227e75b6cbba0d22552fbee257df54b85da7e28365f7c67b462b701f87b9957", StoreIds.FileSha256(Quant));
        Assert.Equal("4ab266930065f5346587717d1b69bd1bc598a00a0af736f89fa7eb71cfb0d267", StoreIds.FileSha256(Qangio));
    }

    [Fact]
    public void CrlfAndLfFileBytesHashTheSame()
    {
        var lf = "a,b\n1,2\n"u8.ToArray();
        var crlf = "a,b\r\n1,2\r\n"u8.ToArray();
        Assert.Equal(StoreIds.FileSha256(lf), StoreIds.FileSha256(crlf));
    }

    [Fact]
    public void GroupIdSortsMemberIdsAndIgnoresOrder()
    {
        var dataset = StoreIds.DatasetIdFromFiles(Quant, Qangio);
        var left = StoreIds.GroupId(dataset, ["17", "3", "9"]);
        var right = StoreIds.GroupId(dataset, ["9", "17", "3"]);
        Assert.Equal(left, right);
        Assert.Equal(32, left.Length);
        Assert.NotEqual(left, StoreIds.GroupId(dataset, ["3", "9"]));
        Assert.NotEqual(left, StoreIds.GroupId(StoreIds.DatasetId("aa", "bb"), ["3", "9", "17"]));
    }

    [Fact]
    public void FitIdChangesWithRunAndTitleIdFollowsTheCanonicalTitle()
    {
        var titleId = StoreIds.TitleId("ln(ncpv1) VS ln(cac0)");
        Assert.Equal(TitleLanguage.Parse("Ln(Ncpv1) vs. Ln(Cac0)").TitleId, titleId);
        var groupId = StoreIds.GroupId("dataset", ["1", "2"]);
        var runA = StoreIds.NewRunId();
        var runB = StoreIds.NewRunId();
        Assert.NotEqual(runA, runB);
        Assert.NotEqual(StoreIds.FitId(titleId, groupId, runA), StoreIds.FitId(titleId, groupId, runB));
        Assert.Equal(StoreIds.FitId(titleId, groupId, runA), StoreIds.FitId(titleId, groupId, runA));
    }
}
