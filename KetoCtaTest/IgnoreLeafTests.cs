using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class IgnoreLeafTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void DataRowEightyNineIsIgnoreAndKeepsTheClericalErrorValues()
    {
        var subjects = DatasetLoader.LoadSubjects(Quant);
        var ignored = subjects.Single(subject => subject.Id == "89");
        var next = subjects.Single(subject => subject.Id == "90");

        Assert.Equal(100, subjects.Count);
        Assert.Equal("1", subjects[0].Id);
        Assert.Equal("89", subjects[88].Id);
        Assert.Equal("90", subjects[89].Id);
        Assert.Equal("100", subjects[99].Id);

        Assert.Equal(LeafSetName.Ignore, ignored.MemberSet);
        Assert.True(ignored.IsIgnore);
        Assert.False(ignored.IsAlpha);
        Assert.False(ignored.IsBeta);
        Assert.False(ignored.IsZeta);
        Assert.False(ignored.IsGamma);
        Assert.False(ignored.IsTheta);
        Assert.False(ignored.IsEta);

        Assert.Equal(5, ignored.Get("Tps", 0));
        Assert.Equal(4, ignored.Get("Tps", 1));
        Assert.Equal(135, ignored.Get("Cac", 0));
        Assert.Equal(135, ignored.Get("Cac", 1));
        Assert.Equal(46.2, ignored.Get("Ncpv", 0));
        Assert.Equal(41.7, ignored.Get("Ncpv", 1));
        Assert.Equal(8.4, ignored.Get("Tcpv", 0));
        Assert.Equal(7.9, ignored.Get("Tcpv", 1));
        Assert.Equal(0.093, ignored.Get("Pav", 0));
        Assert.Equal(0.067, ignored.Get("Pav", 1));

        Assert.Equal(LeafSetName.Eta, next.MemberSet);
        Assert.Equal(5, next.Get("Tps", 0));
        Assert.Equal(6, next.Get("Tps", 1));
        Assert.Equal(388, next.Get("Cac", 0));
        Assert.Equal(400, next.Get("Cac", 1));
    }

    [Fact]
    public void IgnoredSubjectsAreExcludedFromEveryAnalysisSet()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var ignored = miner.AllSubjects.Single(subject => subject.Id == "89");

        Assert.Equal(LeafSetName.Ignore, ignored.MemberSet);
        Assert.Equal(["89"], miner.Ignore.Select(subject => subject.Id).ToArray());
        Assert.DoesNotContain(miner.Omega, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.Alpha, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.Beta, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.Zeta, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.Gamma, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.Theta, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.Eta, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.BetaUZeta, subject => subject.Id == "89");
        Assert.DoesNotContain(miner.Elements, subject => subject.Id == "89");

        Assert.False(SetRules.IsAlpha(ignored));
        Assert.False(SetRules.IsBeta(ignored));
        Assert.False(SetRules.IsZeta(ignored));
        Assert.False(TitleRuntime.IsMember(ignored, "Omega"));
        Assert.False(TitleRuntime.IsMember(ignored, "Alpha"));
        Assert.False(TitleRuntime.IsMember(ignored, "Beta"));
        Assert.False(TitleRuntime.IsMember(ignored, "Zeta"));
        Assert.False(TitleRuntime.IsMember(ignored, "Gamma"));
        Assert.False(TitleRuntime.IsMember(ignored, "Theta"));
        Assert.False(TitleRuntime.IsMember(ignored, "Eta"));
        Assert.False(TitleRuntime.IsMember(ignored, "BetaUZeta"));

        Assert.Equal(99, miner.Omega.Length);
        Assert.Equal(10, miner.Zeta.Length);
        Assert.Contains(miner.Omega, subject => subject.Id == "90");
        Assert.Equal("90", miner.AllSubjects.Single(subject => subject.Id == "90").Id);
    }

    [Fact]
    public void ConstructedSubjectsAreNotIgnoredJustBecauseTheirIdIsEightyNine()
    {
        var constructed = SubjectTestHelper.TwoVisit("89", tps0: 5, cac0: 135, tps1: 4, cac1: 135);

        Assert.Equal(LeafSetName.Zeta, constructed.MemberSet);
        Assert.True(constructed.IsZeta);
        Assert.False(constructed.IsIgnore);
    }

    [Fact]
    public void LoaderIgnoresTheOneBasedDataRowEvenWhenEarlierRowsAreSkipped()
    {
        const string header =
            "V1_Total_Plaque_Score,V2_Total_Plaque_Score,V1_CAC,V2_CAC,V1_Non_Calcified_Plaque_Volume,V2_Non_Calcified_Plaque_Volume,V1_Total_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V1_Percent_Atheroma_Volume,V2_Percent_Atheroma_Volume";
        const string good = "1,2,3,4,5.5,6.5,7.5,8.5,0.1,0.2";
        var rows = new List<string> { header };
        for (var i = 1; i <= 90; i++)
            rows.Add(i == 2 ? "not-a-number,0,0,0,9.3,18.8,0,0,0.004,0.007" : good);

        using var reader = new StringReader(string.Join('\n', rows));
        var subjects = DatasetLoader.LoadSubjects(reader);
        var ignored = subjects.Single(subject => subject.Id == "89");
        var next = subjects.Single(subject => subject.Id == "90");

        Assert.Equal(LeafSetName.Ignore, ignored.MemberSet);
        Assert.NotEqual(LeafSetName.Ignore, next.MemberSet);
        Assert.Equal("90", next.Id);
        Assert.DoesNotContain(subjects, subject => subject.Id == "2");
    }
}
