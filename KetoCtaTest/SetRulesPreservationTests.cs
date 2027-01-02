using DataMiner;
using Keto_Cta;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class SetRulesPreservationTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    private static readonly string GoldenPath = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "TestData", "set-membership-golden-master.csv"));

    [Fact]
    public void GoldenMembershipFromMasterIsUnchanged()
    {
        var golden = ReadGolden();
        var miner = new GoldMiner(Quant, Qangio);
        var loaded = DatasetLoader.LoadSubjects(Quant, ReadQangio());

        Assert.Equal(100, golden.Count);
        Assert.Equal(golden.Count, loaded.Count);
        Assert.Equal(99, miner.Elements.Count());

        var byId = loaded.ToDictionary(element => element.Id);
        foreach (var row in golden)
        {
            Assert.True(byId.TryGetValue(row.Id, out var element), $"Missing subject {row.Id}");
            Assert.Equal(row.MemberSet, element!.MemberSet.ToString());
            Assert.Equal(row.Omega, Contains(miner.Omega, row.Id));
            Assert.Equal(row.Alpha, Contains(miner.Alpha, row.Id));
            Assert.Equal(row.Beta, Contains(miner.Beta, row.Id));
            Assert.Equal(row.Zeta, Contains(miner.Zeta, row.Id));
            Assert.Equal(row.Gamma, Contains(miner.Gamma, row.Id));
            Assert.Equal(row.Eta, Contains(miner.Eta, row.Id));
            Assert.Equal(row.Theta, Contains(miner.Theta, row.Id));
            Assert.Equal(row.BetaUZeta, Contains(miner.BetaUZeta, row.Id));
        }
    }

    [Fact]
    public void RealDatasetKeepsMasterSetCountsAndZetaMembers()
    {
        var miner = new GoldMiner(Quant, Qangio);

        Assert.Equal(99, miner.Omega.Length);
        Assert.Equal(89, miner.Alpha.Length);
        Assert.Equal(40, miner.Beta.Length);
        Assert.Equal(10, miner.Zeta.Length);
        Assert.Equal(49, miner.Gamma.Length);
        Assert.Equal(23, miner.Theta.Length);
        Assert.Equal(17, miner.Eta.Length);
        Assert.Equal(50, miner.BetaUZeta.Length);
        Assert.Equal(["51", "54", "55", "56", "63", "65", "66", "77", "94", "95"],
            miner.Zeta.Select(element => element.Id).ToArray());
        Assert.Equal(["89"], miner.Ignore.Select(element => element.Id).ToArray());
    }

    [Fact]
    public void RealDatasetSetsPartitionAsOnMaster()
    {
        var miner = new GoldMiner(Quant, Qangio);
        AssertPartition(
            miner.AllSubjects,
            miner.Omega,
            miner.Alpha,
            miner.Beta,
            miner.Zeta,
            miner.Gamma,
            miner.Eta,
            miner.Theta,
            miner.BetaUZeta);
    }

    [Fact]
    public void ConstructedEdgeCasesKeepTheSameLeavesAndPartition()
    {
        var tpsFallsCacZeroBothVisits = ElementWith("tps-falls-cac-zero", tps0: 5, tps1: 4, cac0: 0, cac1: 0);
        var cacFallsToZero = ElementWith("cac-falls-to-zero", tps0: 1, tps1: 1, cac0: 5, cac1: 0);
        var cacChangeExactlyTen = ElementWith("cac-change-exactly-10", tps0: 1, tps1: 2, cac0: 5, cac1: 15);
        var cacChangeJustAboveTen = ElementWith("cac-change-just-above-10", tps0: 1, tps1: 2, cac0: 5, cac1: 16);
        var gammaCacZeroBothVisits = ElementWith("gamma-cac-zero", tps0: 1, tps1: 2, cac0: 0, cac1: 0);

        Assert.Equal(LeafSetName.Zeta, tpsFallsCacZeroBothVisits.MemberSet);
        Assert.Equal(LeafSetName.Zeta, cacFallsToZero.MemberSet);
        Assert.Equal(LeafSetName.Theta, cacChangeExactlyTen.MemberSet);
        Assert.Equal(LeafSetName.Eta, cacChangeJustAboveTen.MemberSet);
        Assert.Equal(LeafSetName.Gamma, gammaCacZeroBothVisits.MemberSet);

        Assert.Equal(LeafSetName.Zeta, SetRules.ComputeSetState(tpsFallsCacZeroBothVisits));
        Assert.Equal(LeafSetName.Zeta, SetRules.ComputeSetState(cacFallsToZero));
        Assert.Equal(LeafSetName.Theta, SetRules.ComputeSetState(cacChangeExactlyTen));
        Assert.Equal(LeafSetName.Eta, SetRules.ComputeSetState(cacChangeJustAboveTen));

        Subject[] elements =
        [
            tpsFallsCacZeroBothVisits,
            cacFallsToZero,
            cacChangeExactlyTen,
            cacChangeJustAboveTen,
            gammaCacZeroBothVisits
        ];

        AssertPartition(
            elements,
            SetRules.Members(SetName.Omega, elements),
            SetRules.Members(SetName.Alpha, elements),
            SetRules.Members(SetName.Beta, elements),
            SetRules.Members(SetName.Zeta, elements),
            SetRules.Members(SetName.Gamma, elements),
            SetRules.Members(SetName.Eta, elements),
            SetRules.Members(SetName.Theta, elements),
            SetRules.Members(SetName.BetaUZeta, elements));
    }

    private static void AssertPartition(
        Subject[] elements,
        Subject[] omega,
        Subject[] alpha,
        Subject[] beta,
        Subject[] zeta,
        Subject[] gamma,
        Subject[] eta,
        Subject[] theta,
        Subject[] betaUZeta)
    {
        var omegaIds = Ids(omega);
        var alphaIds = Ids(alpha);
        var betaIds = Ids(beta);
        var zetaIds = Ids(zeta);
        var gammaIds = Ids(gamma);
        var etaIds = Ids(eta);
        var thetaIds = Ids(theta);
        var betaUZetaIds = Ids(betaUZeta);

        Assert.Empty(zetaIds.Intersect(gammaIds));
        Assert.Empty(zetaIds.Intersect(etaIds));
        Assert.Empty(zetaIds.Intersect(thetaIds));
        Assert.Empty(gammaIds.Intersect(etaIds));
        Assert.Empty(gammaIds.Intersect(thetaIds));
        Assert.Empty(etaIds.Intersect(thetaIds));

        var leafUnion = zetaIds.Union(gammaIds).Union(etaIds).Union(thetaIds).ToHashSet();
        Assert.Equal(omegaIds, leafUnion);
        Assert.Equal(omega.Length, zeta.Length + gamma.Length + eta.Length + theta.Length);

        Assert.Empty(alphaIds.Intersect(zetaIds));
        Assert.Equal(omegaIds, alphaIds.Union(zetaIds).ToHashSet());

        Assert.Empty(betaIds.Intersect(gammaIds));
        Assert.Equal(alphaIds, betaIds.Union(gammaIds).ToHashSet());

        Assert.Empty(etaIds.Intersect(thetaIds));
        Assert.Equal(betaIds, etaIds.Union(thetaIds).ToHashSet());

        Assert.Equal(betaIds.Union(zetaIds).ToHashSet(), betaUZetaIds);

        Assert.All(elements, element =>
        {
            if (element.MemberSet == LeafSetName.Ignore)
            {
                Assert.True(element.IsIgnore);
                Assert.False(element.IsZeta);
                Assert.False(element.IsGamma);
                Assert.False(element.IsEta);
                Assert.False(element.IsTheta);
                Assert.False(element.IsAlpha);
                Assert.False(element.IsBeta);
                Assert.DoesNotContain(element.Id, omegaIds);
                Assert.DoesNotContain(element.Id, alphaIds);
                Assert.DoesNotContain(element.Id, betaIds);
                Assert.DoesNotContain(element.Id, zetaIds);
                Assert.DoesNotContain(element.Id, gammaIds);
                Assert.DoesNotContain(element.Id, etaIds);
                Assert.DoesNotContain(element.Id, thetaIds);
                Assert.DoesNotContain(element.Id, betaUZetaIds);
                return;
            }

            var leaves = new[] { element.IsZeta, element.IsGamma, element.IsEta, element.IsTheta }.Count(flag => flag);
            Assert.Equal(1, leaves);
            Assert.Contains(element.MemberSet, new[] { LeafSetName.Zeta, LeafSetName.Gamma, LeafSetName.Eta, LeafSetName.Theta });
            Assert.Equal(element.IsZeta, element.MemberSet == LeafSetName.Zeta);
            Assert.Equal(element.IsGamma, element.MemberSet == LeafSetName.Gamma);
            Assert.Equal(element.IsEta, element.MemberSet == LeafSetName.Eta);
            Assert.Equal(element.IsTheta, element.MemberSet == LeafSetName.Theta);
            Assert.Equal(element.IsAlpha, element.MemberSet is LeafSetName.Gamma or LeafSetName.Eta or LeafSetName.Theta);
            Assert.Equal(element.IsBeta, element.IsAlpha && (element.Get("Cac", 0) != 0 || element.Get("Cac", 1) != 0));
        });
    }

    private static HashSet<string> Ids(IEnumerable<Subject> elements) =>
        elements.Select(element => element.Id).ToHashSet();

    private static bool Contains(IEnumerable<Subject> elements, string id) =>
        elements.Any(element => element.Id == id);

    private static Subject ElementWith(string id, int tps0, int tps1, int cac0, int cac1) =>
        SubjectTestHelper.TwoVisit(id, tps0, cac0, tps1, cac1);

    private static List<QAngio> ReadQangio()
    {
        var list = new List<QAngio>();
        foreach (var line in File.ReadAllLines(Qangio).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var parts = DatasetLoader.SplitCsvLine(line);
            list.Add(new QAngio(int.Parse(parts[0]), double.Parse(parts[1]), double.Parse(parts[2])));
        }

        return list;
    }

    private static List<GoldenRow> ReadGolden()
    {
        var path = File.Exists(GoldenPath)
            ? GoldenPath
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "TestData", "set-membership-golden-master.csv"));
        Assert.True(File.Exists(path), $"Golden membership file not found: {GoldenPath}");

        var rows = new List<GoldenRow>();
        foreach (var line in File.ReadAllLines(path).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var parts = line.Split(',');
            rows.Add(new GoldenRow(
                parts[0],
                parts[1],
                parts[2] == "1",
                parts[3] == "1",
                parts[4] == "1",
                parts[5] == "1",
                parts[6] == "1",
                parts[7] == "1",
                parts[8] == "1",
                parts[9] == "1"));
        }

        return rows;
    }

    private sealed record GoldenRow(
        string Id,
        string MemberSet,
        bool Omega,
        bool Alpha,
        bool Beta,
        bool Zeta,
        bool Gamma,
        bool Eta,
        bool Theta,
        bool BetaUZeta);
}
