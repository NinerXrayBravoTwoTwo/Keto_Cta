using System.Text.Json;
using DataMiner;
using DataMiner.Store;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;
using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class FitComparisonTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    private static readonly (string Id, double X, double Y)[] Worked =
    [
        ("1", 1, 2.0), ("2", 2, 2.4), ("3", 3, 3.5), ("4", 4, 4.1),
        ("5", 5, 6.8), ("6", 6, 8.2), ("7", 7, 11.5), ("8", 8, 15.0)
    ];

    [Theory]
    [InlineData("Cac1 vs. Cac0 | fit=linear", -12.9340090169, 37.8680180339, 32.1063426589)]
    [InlineData("Cac1 vs. Cac0 | fit=log", -18.0031013839, 48.0062027678, 42.2445273928)]
    [InlineData("Cac1 vs. Cac0 | fit=exp", -2.4243260310, 16.8486520621, 11.0869766871)]
    [InlineData("Cac1 vs. Cac0 | fit=power", -12.6867976050, 37.3735952100, 31.6119198350)]
    [InlineData("Cac1 vs. Cac0 | fit=exp +2", -5.3691185591, 22.7382371183, 16.9765617433)]
    [InlineData("Cac1 vs. Cac0 | fit=exp +2 unsigned", -5.3691185591, 22.7382371183, 16.9765617433)]
    [InlineData("Cac1 vs. Cac0 | fit=power +1:2", -12.7332795987, 37.4665591974, 31.7048838224)]
    public void WorkedDatasetThroughKetoTitlesMatchesTheNote(string title, double logLikelihood, double aicc, double bic)
    {
        var parsed = TitleLanguage.Parse(title);
        var points = Worked.Select(point => (point.Id, point.X, point.Y)).ToList();
        var fit = FitLibrary.Fit(points, parsed.Fit);

        Assert.Equal(logLikelihood, fit.LogLikelihood, 10);
        Assert.Equal(aicc, fit.Aicc(), 10);
        Assert.Equal(bic, fit.Bic(), 10);
    }

    [Fact]
    public void ShorthandAndExplicitSpellingsShareAGroup()
    {
        var miner = Miner();
        var shorthand = DustOn(miner, SetName.Beta, "Ncpv1 vs. Ncpv0 | fit=power +1:2");
        var explicitTitle = DustOn(miner, SetName.Beta, "Ncpv1 vs. Ncpv0 | fit=power +x1 +y2");
        var linear = DustOn(miner, SetName.Beta, "Ncpv1 vs. Ncpv0");
        var linearSuffix = DustOn(miner, SetName.Beta, "Ncpv1 vs. Ncpv0 | fit=linear");

        Assert.Equal(TitleLanguage.Parse(shorthand.RegressionName).BaseTitleId, TitleLanguage.Parse(explicitTitle.RegressionName).BaseTitleId);
        Assert.True(FitComparison.Comparable(shorthand, explicitTitle));
        Assert.True(FitComparison.Comparable(linear, linearSuffix));

        var rows = FitComparison.Annotate([shorthand, explicitTitle, linear, linearSuffix]);
        Assert.Equal(rows[0].GroupId, rows[1].GroupId);
        Assert.Equal(rows[2].GroupId, rows[3].GroupId);
        Assert.Equal(rows[0].GroupId, rows[2].GroupId);
    }

    [Fact]
    public void DifferentExpressionsSetsAndSubjectsStayApart()
    {
        var miner = Miner();
        var left = DustOn(miner, SetName.Beta, "Ncpv1 vs. Ncpv0");
        var otherExpr = DustOn(miner, SetName.Beta, "Cac1 vs. Cac0");
        var otherSet = DustOn(miner, SetName.Zeta, "Ncpv1 vs. Ncpv0");
        var logged = DustOn(miner, SetName.Beta, "Ln(Ncpv1) vs. Ncpv0");

        Assert.False(FitComparison.Comparable(left, otherExpr));
        Assert.False(FitComparison.Comparable(left, otherSet));
        Assert.False(FitComparison.Comparable(left, logged));

        var rows = FitComparison.Annotate([left, otherExpr, otherSet, logged]);
        Assert.Equal(4, rows.Select(row => row.GroupId).Distinct().Count());
    }

    [Fact]
    public void SignedAndUnsignedPowerFitsOnBetaUZetaAreSeparateGroups()
    {
        var miner = Miner();
        const string signed = "Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +x30 +y10";
        const string unsigned = "Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +x10 +y100 unsigned";
        var signedDust = DustOn(miner, SetName.BetaUZeta, signed);
        var unsignedDust = DustOn(miner, SetName.BetaUZeta, unsigned);

        Assert.Equal(50, (int)signedDust.N);
        Assert.Equal(44, (int)unsignedDust.N);
        Assert.False(FitComparison.Comparable(signedDust, unsignedDust));
        Assert.True(double.IsNaN(FitLikelihood.DeltaAicc(unsignedDust.Regression, signedDust.Regression)));

        var rows = FitComparison.Annotate([signedDust, unsignedDust]);
        Assert.NotEqual(rows[0].GroupId, rows[1].GroupId);
        Assert.Equal("A", rows[0].GroupLetter);
        Assert.Equal("B", rows[1].GroupLetter);
        Assert.Equal(0, rows[0].DeltaAicc);
        Assert.Equal(0, rows[1].DeltaAicc);
    }

    [Fact]
    public void EqualNWithDifferentSubjectsAreSeparateGroups()
    {
        var first = HandDust("Ncpv1 vs. Ncpv0", SetName.Beta, [("a", 1, 2), ("b", 2, 3), ("c", 3, 5), ("d", 4, 4)]);
        var second = HandDust("Ncpv1 vs. Ncpv0", SetName.Beta, [("a", 1, 2), ("b", 2, 3), ("c", 3, 5), ("e", 4, 4)]);
        Assert.Equal(first.N, second.N);
        Assert.False(FitComparison.Comparable(first, second));

        var rows = FitComparison.Annotate([first, second]);
        Assert.NotEqual(rows[0].GroupId, rows[1].GroupId);
        Assert.NotNull(rows[0].GroupLetter);
        Assert.NotNull(rows[1].GroupLetter);
    }

    [Fact]
    public void FilteringAndLimitingDoNotChangeDeltaAiccOrQ()
    {
        using var session = MineSession(
        [
            "Ncpv1 vs. Ncpv0",
            "Ncpv1 vs. Ncpv0 | fit=exp",
            "Cac1 vs. Cac0",
            "Cac1 vs. Cac0 | fit=power +10",
            "Cac1 vs. Cac0 | fit=power +100"
        ]);

        var all = session.Query(null, 500, null, null);
        var filtered = session.Query("Cac1", 2, 0.5, ["Beta"]);
        Assert.True(filtered.Dusts.Count <= 2);
        Assert.True(all.Dusts.Count > filtered.Dusts.Count);

        foreach (var row in filtered.Dusts)
        {
            var match = all.Dusts.Single(item => item.Title == row.Title && item.Set == row.Set);
            Assert.Equal(match.DeltaAicc, row.DeltaAicc);
            Assert.Equal(match.Q, row.Q);
            Assert.Equal(match.Aicc, row.Aicc);
        }

        Assert.Equal(all.QValidCount, filtered.QValidCount);
    }

    [Fact]
    public void SortingKeepsGroupsTogetherAndPutsUndefinedLast()
    {
        var miner = Miner();
        var rows = FitComparison.Annotate(
        [
            DustOn(miner, SetName.Beta, "Cac1 vs. Cac0"),
            DustOn(miner, SetName.Beta, "Cac1 vs. Cac0 | fit=exp"),
            DustOn(miner, SetName.Zeta, "Ncpv1 vs. Ncpv0"),
            DustOn(miner, SetName.Beta, "Ncpv1 vs. Ncpv0")
        ]).ToList();

        var undefined = rows[0] with { Aicc = double.NaN };
        rows[0] = undefined;
        var sorted = FitComparison.Sort(rows, "aicc", ascending: true);
        var groupIds = sorted.Select(row => row.GroupId).ToList();
        for (var i = 1; i < groupIds.Count; i++)
        {
            if (groupIds[i] == groupIds[i - 1])
                continue;
            Assert.DoesNotContain(groupIds[i], groupIds.Take(i));
        }

        foreach (var group in sorted.GroupBy(row => row.GroupId))
        {
            var members = group.ToList();
            var seenUndefined = false;
            foreach (var row in members)
            {
                if (double.IsNaN(row.Aicc))
                    seenUndefined = true;
                else
                    Assert.False(seenUndefined);
            }
        }

        Assert.Contains(sorted, row => double.IsNaN(row.Aicc));
    }

    [Fact]
    public void ScatterStereoAndStackedMatchTheLibrary()
    {
        var miner = Miner();
        const string title = "Cac1 vs. Cac0 | fit=exp +2";
        var dust = DustOn(miner, SetName.Omega, title);
        var series = ScatterSeries.Build(miner, title, "Omega");
        Assert.Equal(dust.Regression.LogLikelihood, series.Fit.LogLikelihood);
        Assert.Equal(dust.Regression.Aicc(), series.Fit.Aicc);
        Assert.Equal(dust.Regression.Bic(), series.Fit.Bic);

        using var stacked = JsonDocument.Parse(StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = title,
            ["set1"] = "Omega",
            ["title2"] = title,
            ["set2"] = "Alpha"
        }));
        var levels = stacked.RootElement.GetProperty("levels");
        Assert.Equal(JsonValueKind.Number, levels[0].GetProperty("aicc").ValueKind);
        Assert.True(stacked.RootElement.GetProperty("sameDependent").GetBoolean());
        Assert.Equal(JsonValueKind.Object, stacked.RootElement.GetProperty("jointFit").ValueKind);

        var omega = miner.AuDust(SetName.Omega, title)!;
        var alpha = miner.AuDust(SetName.Alpha, title)!;
        var rebuilt = RebuildStack(omega, alpha, title);
        Assert.Equal(rebuilt.Levels[0].Aicc, levels[0].GetProperty("aicc").GetDouble());
        Assert.Equal(rebuilt.Levels[0].Bic, levels[0].GetProperty("bic").GetDouble());
        Assert.Equal(rebuilt.LogLikelihood, stacked.RootElement.GetProperty("jointFit").GetProperty("logLikelihood").GetDouble());
        Assert.Equal(rebuilt.Aicc(), stacked.RootElement.GetProperty("jointFit").GetProperty("aicc").GetDouble());
        Assert.Equal(rebuilt.Bic(), stacked.RootElement.GetProperty("jointFit").GetProperty("bic").GetDouble());

        var stereo = stacked.RootElement.GetProperty("stereoComparison");
        Assert.False(stereo.GetProperty("comparable").GetBoolean());
        Assert.Equal("not comparable", stereo.GetProperty("text").GetString());
        Assert.Equal(omega.Regression.Aicc(), stereo.GetProperty("aiccA").GetDouble());
        Assert.Equal(alpha.Regression.Bic(), stereo.GetProperty("bicB").GetDouble());
    }

    [Fact]
    public void StackWithDifferentDependentExpressionsHasNoJointLine()
    {
        var miner = Miner();
        using var stacked = JsonDocument.Parse(StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Cac1 vs. Cac0",
            ["set1"] = "Beta",
            ["title2"] = "Ncpv1 vs. Ncpv0",
            ["set2"] = "Beta"
        }));
        Assert.False(stacked.RootElement.GetProperty("sameDependent").GetBoolean());
        Assert.Equal(JsonValueKind.Null, stacked.RootElement.GetProperty("jointFit").ValueKind);
    }

    [Fact]
    public void DisplayedQEqualsOneLibraryCallOverDistinctSessionKeys()
    {
        using var session = MineSession(["Cac1 vs. Cac0", "Cac1 vs. Cac0", "Ncpv1 vs. Ncpv0"]);
        var compared = session.ComparedSession();
        var distinct = new List<Dust>();
        var seen = new HashSet<Guid>();
        foreach (var row in compared)
        {
            if (seen.Add(row.Dust.Key))
                distinct.Add(row.Dust);
        }

        Assert.True(compared.Count > distinct.Count);
        var q = RegressionQValue.BenjaminiHochberg(distinct.Select(dust => dust.PValue).ToArray());
        var byKey = distinct.Select((dust, index) => (dust.Key, q[index])).ToDictionary(item => item.Key, item => item.Item2);
        foreach (var row in compared)
            Assert.Equal(byKey[row.Dust.Key], row.Q);

        var query = session.Query(null, 500, null, null);
        Assert.Equal(distinct.Count(dust => double.IsFinite(dust.PValue) && dust.PValue >= 0 && dust.PValue <= 1), query.QValidCount);
        foreach (var row in query.Dusts)
        {
            var match = compared.First(item => item.Dust.RegressionName == row.Title && item.Dust.SetName.ToString() == row.Set);
            Assert.Equal(match.Q, row.Q);
        }
    }

    [Fact]
    public void TunedXOffsetRaisesKAndMarksTheRow()
    {
        using var session = MineSession(
        [
            "Cac1 vs. Cac0 | fit=power +1:100",
            "Cac1 vs. Cac0 | fit=power +10:100",
            "Cac1 vs. Cac0 | fit=linear"
        ]);
        var compared = session.ComparedSession();
        var tuned = compared.Where(row => row.Dust.RegressionName.Contains("+1:100") || row.Dust.RegressionName.Contains("+10:100")).ToList();
        Assert.NotEmpty(tuned);
        Assert.All(tuned, row =>
        {
            Assert.Equal(1, row.ExtraParameters);
            Assert.Equal(4, row.K);
            Assert.Equal("k = 4: x offset tuned", row.KMark);
            Assert.Equal(row.Dust.Regression.Aicc(1), row.Aicc);
        });
        Assert.All(compared.Where(row => row.Dust.RegressionName.Contains("linear") || !row.Dust.RegressionName.Contains("fit=")), row =>
        {
            Assert.Equal(0, row.ExtraParameters);
            Assert.Null(row.KMark);
        });

        var scatter = session.Scatter("Cac1 vs. Cac0 | fit=power +1:100", "Beta");
        Assert.Equal(1, scatter.Fit.ExtraParameters);
        Assert.Equal("k = 4: x offset tuned", scatter.Fit.KMark);
        var typed = ScatterSeries.Build(Miner(), "Cac1 vs. Cac0 | fit=power +1:100", "Beta");
        Assert.Equal(0, typed.Fit.ExtraParameters);
        Assert.Null(typed.Fit.KMark);
    }

    [Fact]
    public void SavedRecordRecomputesLikelihoodAndMarksAChangedHash()
    {
        var miner = Miner();
        var store = new MemoryResultStore();
        var run = new MiningRun(miner, store, purpose: "fit comparison", app: "test", saved: false);
        const string title = "Cac1 vs. Cac0";
        run.RecordTitle(title, miner.GoldDust(title));
        run.Finish();

        var display = SavedFitRecompute.ForRun(miner, store, run.Run.RunId);
        Assert.Equal(8, display.Count);
        var omega = display.Single(item => item.Set == "Omega");
        var dust = miner.AuDust(SetName.Omega, title)!;
        Assert.False(omega.Recomputed);
        Assert.Equal(dust.Regression.LogLikelihood, omega.LogLikelihood);
        Assert.Equal(dust.Regression.Aicc(), omega.Aicc);
        Assert.Equal(dust.Regression.Bic(), omega.Bic);

        var stale = omega.Record;
        stale.ResultHash = "0";
        var groups = store.ReadGroups().ToDictionary(group => group.GroupId, group => group);
        var remarked = SavedFitRecompute.Recompute(miner, [stale], store.ReadRuns().Last(), groups);
        Assert.True(remarked[0].Recomputed);
        Assert.Equal("recomputed on the current dataset", remarked[0].RecomputedNote);
        Assert.Equal(dust.Regression.Aicc(), remarked[0].Aicc);
    }

    private static GoldMiner Miner() => new(Quant, Qangio);

    private static Dust DustOn(GoldMiner miner, SetName set, string title)
    {
        var dust = miner.AuDust(set, title);
        Assert.NotNull(dust);
        return dust!;
    }

    private static Dust HandDust(string title, SetName set, (string Id, double X, double Y)[] points)
    {
        var regression = new RegressionPvalue(points.Select(point => (point.Id, point.X, point.Y)).ToList());
        return new Dust(set, title, regression, RankKind.None, RankKind.None);
    }

    private static BackgroundMinerSession MineSession(IReadOnlyList<string> titles)
    {
        var session = new BackgroundMinerSession(Quant, Qangio, maxTitles: 50);
        session.Start();
        session.Enqueue(titles);
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            var status = session.Status();
            if (status.TitlesDone >= titles.Count && status.TitlesQueued == 0 && status.Dusts > 0)
            {
                session.Stop();
                return session;
            }

            Thread.Sleep(30);
        }

        session.Dispose();
        throw new TimeoutException("Timed out waiting for the miner.");
    }

    private static StackedRegressionResult RebuildStack(Dust first, Dust second, string title)
    {
        var fit = TitleLanguage.Parse(title).Fit;
        var inputs = new[]
        {
            StackedLevelInput.WithIds(1, first.RegressionName, first.Regression.IdPoints.Zip(first.Regression.CurveResiduals(), (id, point) => (id, point.X, point.Y)).ToList()),
            StackedLevelInput.WithIds(2, second.RegressionName, second.Regression.IdPoints.Zip(second.Regression.CurveResiduals(), (id, point) => (id, point.X, point.Y)).ToList())
        };
        return fit.HasOffset
            ? StackedRegression.Fit(inputs, FitLibrary.Transform(fit), 0.95, outOfDomain: OutOfDomainPoints.Drop)
            : StackedRegression.Fit(inputs, 0.95, curve: FitLibrary.StandardCurve(fit.Model), outOfDomain: OutOfDomainPoints.Drop);
    }
}
