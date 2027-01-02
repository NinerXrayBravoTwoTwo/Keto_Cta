using System.Text.Json;
using DataMiner;
using Keto_Cta;
using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class LeafMembershipTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void MemberSetIsOneLeafAndPriorityBreaksTiesInConstructorOrder()
    {
        Assert.Equal("Zeta", LeafMembership.For(ElementWith(tps0: 5, tps1: 4, cac0: 0, cac1: 0)));
        Assert.Equal("Gamma", LeafMembership.For(ElementWith(tps0: 1, tps1: 2, cac0: 0, cac1: 0)));
        Assert.Equal("Eta", LeafMembership.For(ElementWith(tps0: 1, tps1: 2, cac0: 1, cac1: 20)));
        Assert.Equal("Theta", LeafMembership.For(ElementWith(tps0: 1, tps1: 2, cac0: 5, cac1: 10)));

        Assert.Equal(["Ignore", "Zeta", "Gamma", "Eta", "Theta"], LeafMembership.Priority);
        Assert.Equal("Ignore", LeafMembership.Choose(["Ignore", "Zeta"]));
        Assert.Equal("Zeta", LeafMembership.Choose(["Eta", "Zeta", "Gamma"]));
        Assert.Equal("Gamma", LeafMembership.Choose(["Theta", "Gamma"]));
        Assert.Equal("Eta", LeafMembership.Choose(["Theta", "Eta"]));
        Assert.Equal("Theta", LeafMembership.Choose(["Theta"]));
        Assert.Null(LeafMembership.Choose(["Beta", "Alpha", "Omega", null, ""]));
    }

    [Fact]
    public void StudySubjectsPartitionTheFourLeaves()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var zeta = miner.Zeta.Select(element => element.Id).ToHashSet();
        var gamma = miner.Gamma.Select(element => element.Id).ToHashSet();
        var eta = miner.Eta.Select(element => element.Id).ToHashSet();
        var theta = miner.Theta.Select(element => element.Id).ToHashSet();

        Assert.Empty(zeta.Intersect(gamma));
        Assert.Empty(zeta.Intersect(eta));
        Assert.Empty(zeta.Intersect(theta));
        Assert.Empty(gamma.Intersect(eta));
        Assert.Empty(gamma.Intersect(theta));
        Assert.Empty(eta.Intersect(theta));

        var union = zeta.Union(gamma).Union(eta).Union(theta).ToHashSet();
        Assert.Equal(miner.Omega.Select(element => element.Id).ToHashSet(), union);
        Assert.Equal(miner.Omega.Length, zeta.Count + gamma.Count + eta.Count + theta.Count);
        Assert.All(miner.Elements, element => Assert.Equal(element.MemberSet.ToString(), LeafMembership.For(element)));
        Assert.Equal(10, zeta.Count);
        Assert.DoesNotContain("89", union);
        Assert.Equal(49, gamma.Count);
        Assert.Equal(17, eta.Count);
        Assert.Equal(23, theta.Count);
    }

    [Fact]
    public void StackedPointsCarryTheLeafAndKeepLibraryNumbers()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var json = StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv1)",
            ["set1"] = "Omega",
            ["title2"] = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv0)",
            ["set2"] = "Omega",
            ["pair"] = "true"
        });

        using var document = JsonDocument.Parse(json);
        var sets = LeafMembership.ById(miner.Elements);
        var seen = new HashSet<string>();
        foreach (var level in document.RootElement.GetProperty("levels").EnumerateArray())
        {
            foreach (var point in level.GetProperty("points").EnumerateArray())
            {
                var id = point.GetProperty("id").GetString();
                Assert.False(string.IsNullOrEmpty(id));
                Assert.Equal(sets[id!], point.GetProperty("set").GetString());
                seen.Add(id!);
            }
        }

        Assert.Equal(4, seen.Select(id => sets[id]).Distinct().Count());
        Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
    }

    [Fact]
    public void AnnotationAddsSetWithoutRewritingNumbers()
    {
        const string json = """{"points":[{"id":"7","x":1.250,"y":2.5}],"displacements":[{"id":"7","x0":1.250}]}""";
        var annotated = LeafMembership.AnnotatePoints(json, new Dictionary<string, string> { ["7"] = "Gamma" });

        Assert.Contains("1.250", annotated);
        using var document = JsonDocument.Parse(annotated);
        Assert.Equal("Gamma", document.RootElement.GetProperty("points")[0].GetProperty("set").GetString());
        Assert.False(document.RootElement.GetProperty("displacements")[0].TryGetProperty("set", out _));
    }

    private static Subject ElementWith(int tps0, int tps1, int cac0, int cac1) =>
        SubjectTestHelper.TwoVisit("id", tps0, cac0, tps1, cac1);
}
