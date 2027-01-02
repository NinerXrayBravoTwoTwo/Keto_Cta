using DataMiner;
using DataMiner.Store;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;
using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class FitOffsetCurveTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Theory]
    [InlineData("signed-x")]
    [InlineData("signed-y")]
    [InlineData("signed-xy")]
    [InlineData("unsigned-x")]
    [InlineData("unsigned-y")]
    [InlineData("unsigned-xy")]
    public void HandCheckedPointsMatchTheLibraryForwardAndInverse(string mode)
    {
        const double a = 0.5;
        var transform = TransformFor(mode, a);
        var (x, y) = SamplePoint(mode);
        var applied = transform.Apply(x, y);

        if (mode.Contains('x'))
        {
            Assert.Equal(ExpectedForward(mode, x, a), applied.x, 12);
            Assert.Equal(x, InverseX(transform, applied.x), 12);
        }
        else
        {
            Assert.Equal(x, applied.x);
        }

        if (mode.Contains('y'))
        {
            Assert.Equal(ExpectedForward(mode, y, a), applied.y, 12);
            Assert.Equal(y, InverseY(transform, applied.y), 12);
        }
        else
        {
            Assert.Equal(y, applied.y);
        }

        if (mode.StartsWith("unsigned", StringComparison.Ordinal))
        {
            Assert.True(double.IsNaN(ExpectedUnsignedForward(-1, a)));
            Assert.True(double.IsNaN(mode.Contains('x')
                ? transform.Apply(-1, Math.Max(y, 0)).x
                : transform.Apply(Math.Max(x, 0), -1).y));
            var below = Math.Log(a) - 0.25;
            Assert.True(double.IsNaN(mode.Contains('y') ? InverseY(transform, below) : InverseX(transform, below)));
        }
        else
        {
            var negative = transform.Apply(mode.Contains('x') ? -x : x, mode.Contains('y') ? -y : y);
            if (mode.Contains('x'))
                Assert.Equal(-ExpectedForward(mode, x, a), negative.x, 12);
            if (mode.Contains('y'))
                Assert.Equal(-ExpectedForward(mode, y, a), negative.y, 12);
        }
    }

    [Theory]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=log +1")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=exp +1")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +1")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=log +1 unsigned")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=exp +1 unsigned")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +1 unsigned")]
    public void ScatterSeriesReturnsOriginalUnitsForEachOffsetMode(string title)
    {
        var miner = new GoldMiner(Quant, Qangio);
        var series = ScatterSeries.Build(miner, title, "Omega");
        var parsed = TitleLanguage.Parse(title);
        var raw = miner.Omega
            .Select(subject => (subject.Id, x: subject.Get("Ncpv", 0), y: subject.Get("Ncpv", 1)))
            .Where(point => double.IsFinite(point.x) && double.IsFinite(point.y))
            .ToList();
        var library = FitLibrary.Fit(raw, parsed.Fit);

        Assert.Equal(FitModifiers.Decoration(parsed.Fit), series.Decoration);
        Assert.Equal((int)library.N, series.Fit.N);
        Assert.Equal(library.CurveResiduals().Select(point => point.X), series.Points.Select(point => point.X));
        Assert.Equal(library.CurveResiduals().Select(point => point.Y), series.Points.Select(point => point.Y));
        Assert.All(series.Points, point =>
        {
            Assert.True(double.IsFinite(point.X));
            Assert.True(double.IsFinite(point.Y));
        });

        Assert.NotNull(series.FitCurve);
        Assert.True(series.FitCurve!.Count >= 2);
        Assert.Equal(library.PredictY(series.FitCurve[0].X), series.FitCurve[0].Fit);

        Assert.NotNull(series.MeanBand);
        Assert.NotNull(series.PredictionBand);
        var sample = series.MeanBand![series.MeanBand.Count / 2];
        var expected = library.CurveMeanResponseInterval(sample.X, series.Level);
        Assert.Equal(expected.Fit, sample.Fit);
        Assert.Equal(expected.Lower, sample.Lower);
        Assert.Equal(expected.Upper, sample.Upper);

        Assert.Equal(library.ExcludedPointCount, raw.Count - (int)library.N);
    }

    [Fact]
    public void UnsignedZeroOffsetDropsNonPositivePointsAndRecordsNExcluded()
    {
        var miner = new GoldMiner(Quant, Qangio);
        const string title = "Cac1 vs. Cac0 | fit=exp +0 unsigned";
        var dust = miner.AuDust(SetName.Omega, title);
        Assert.NotNull(dust);
        var raw = miner.Omega
            .Select(subject => (subject.Id, x: subject.Get("Cac", 0), y: subject.Get("Cac", 1)))
            .Where(point => double.IsFinite(point.x) && double.IsFinite(point.y))
            .ToList();
        var library = FitLibrary.Fit(raw, TitleLanguage.Parse(title).Fit);
        Assert.True(library.ExcludedPointCount > 0);
        Assert.Equal(library.N, dust!.N);
        Assert.Equal(library.ExcludedPointCount, dust.Regression.ExcludedPointCount);

        var store = new MemoryResultStore();
        var run = new MiningRun(miner, store, purpose: null, app: "test", saved: false);
        run.RecordTitle(title, miner.GoldDust(title));
        var omega = store.ReadGroups().Single(group => group.Declared?.Name == "Omega");
        var fit = store.FitsForRun(run.Run.RunId).Single(item => item.GroupId == omega.GroupId && item.Status == "ok");
        Assert.Equal(CurveTransform.UnsignedLogY(0).Name, fit.Transform);
        Assert.Equal(raw.Count - (int)library.N, fit.NExcluded);
    }

    [Fact]
    public void UnsignedBandsAreNaNWhereTheInverseLeavesTheDomain()
    {
        var points = new List<(string id, double x, double y)>
        {
            ("a", 1, 4),
            ("b", 2, 2),
            ("c", 3, 0.5),
            ("d", 4, 0.1),
            ("e", 5, 0.05)
        };
        var fit = new FitSpec(FitModel.Exp, OffsetY: 1, Unsigned: true);
        var regression = FitLibrary.Fit(points, fit);
        var (mean, prediction) = ScatterSeries.Intervals(regression, 0.95);
        Assert.NotNull(mean);
        Assert.NotNull(prediction);

        var sawNaN = false;
        foreach (var row in mean!)
        {
            var library = regression.CurveMeanResponseInterval(row.X, 0.95);
            Assert.Equal(library.Fit, row.Fit);
            Assert.Equal(library.Lower, row.Lower);
            Assert.Equal(library.Upper, row.Upper);
            if (double.IsNaN(row.Fit) || double.IsNaN(row.Lower) || double.IsNaN(row.Upper))
                sawNaN = true;
        }

        Assert.True(sawNaN, "unsigned bands should be NaN where z < ln(a)");
        Assert.Contains(prediction!, row => double.IsNaN(row.Fit) || double.IsNaN(row.Lower) || double.IsNaN(row.Upper));
    }

    [Fact]
    public void StackedSeriesRefusesMismatchedOffsetsWithAReadableMessage()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var error = Assert.Throws<ArgumentException>(() => StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Ncpv1 vs. Ncpv0 | fit=exp +0.5",
            ["set1"] = "Omega",
            ["title2"] = "Ncpv1 vs. Ncpv0 | fit=exp +1",
            ["set2"] = "Alpha"
        }));
        Assert.Contains("same fit", error.Message);
        Assert.Contains("+1", error.Message);
        Assert.Contains("+0.5", error.Message);

        var unsigned = Assert.Throws<ArgumentException>(() => StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Ncpv1 vs. Ncpv0 | fit=exp +0.5",
            ["set1"] = "Omega",
            ["title2"] = "Ncpv1 vs. Ncpv0 | fit=exp +0.5 unsigned",
            ["set2"] = "Alpha"
        }));
        Assert.Contains("+0.5 unsigned", unsigned.Message);
        Assert.Contains("+0.5", unsigned.Message);
    }

    [Theory]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +1")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=exp +0.5 unsigned")]
    public void EvaluatorScatterAndStackedShareTheSameRegression(string title)
    {
        var miner = new GoldMiner(Quant, Qangio);
        var dust = miner.AuDust(SetName.Omega, title);
        Assert.NotNull(dust);
        var series = ScatterSeries.Build(miner, title, "Omega");
        using var stacked = System.Text.Json.JsonDocument.Parse(StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = title,
            ["set1"] = "Omega",
            ["title2"] = title,
            ["set2"] = "Alpha"
        }));

        var omega = stacked.RootElement.GetProperty("levels").EnumerateArray()
            .Single(level => level.GetProperty("z").GetDouble() == 1);
        Assert.Equal(dust!.Slope, series.Fit.Slope);
        Assert.Equal((int)dust.N, series.Fit.N);
        Assert.Equal(dust.Regression.YIntercept, series.Fit.Intercept);
        Assert.Equal(dust.N, omega.GetProperty("n").GetDouble());
        Assert.Equal(dust.Slope, omega.GetProperty("slope").GetDouble());
        Assert.Equal(FitModifiers.Decoration(TitleLanguage.Parse(title).Fit), series.Decoration);
        Assert.Equal(series.Decoration, omega.GetProperty("decoration").GetString());
    }

    [Fact]
    public void OffsetFitRecordKeepsTheLibraryNameAndLinearizedParameters()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var store = new MemoryResultStore();
        var run = new MiningRun(miner, store, purpose: null, app: "test", saved: false);
        const string title = "Ncpv1 vs. Ncpv0 | fit=exp +1";
        run.RecordTitle(title, miner.GoldDust(title));

        var omega = store.ReadGroups().Single(group => group.Declared?.Name == "Omega");
        var fit = store.FitsForRun(run.Run.RunId).Single(item => item.GroupId == omega.GroupId && item.Status == "ok");
        var dust = miner.AuDust(SetName.Omega, title);
        Assert.NotNull(dust);

        Assert.Equal("exp", fit.Model);
        Assert.Equal(CurveTransform.SignedLogY(1).Name, fit.Transform);
        Assert.Equal(["intercept", "m"], fit.Parameters.Select(parameter => parameter.Name).ToArray());
        Assert.All(fit.Parameters, parameter => Assert.Equal("linearized", parameter.Space));
        Assert.Equal(dust!.Regression.YIntercept, fit.Parameters.Single(parameter => parameter.Name == "intercept").Value);
        Assert.Equal(dust.Regression.CurveM, fit.Parameters.Single(parameter => parameter.Name == "m").Value);
        Assert.Equal(CurveFit.Custom, dust.Regression.Curve);
        Assert.True(fit.NExcluded >= 0);
    }

    [Fact]
    public void UnequalPowerOffsetsStoreTheLibraryPerAxisName()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var store = new MemoryResultStore();
        var run = new MiningRun(miner, store, purpose: null, app: "test", saved: false);
        const string title = "Ncpv1 vs. Ncpv0 | fit=power +x10 +y100";
        run.RecordTitle(title, miner.GoldDust(title));

        var omega = store.ReadGroups().Single(group => group.Declared?.Name == "Omega");
        var fit = store.FitsForRun(run.Run.RunId).Single(item => item.GroupId == omega.GroupId && item.Status == "ok");
        Assert.Equal("power", fit.Model);
        Assert.Equal(CurveTransform.SignedLogXY(10, 100).Name, fit.Transform);
        Assert.Equal("signed-log-xy(ax=10,ay=100)", fit.Transform);
        Assert.Equal("Ncpv1 vs. Ncpv0 | fit=power +x10 +y100", fit.Title);
    }

    [Fact]
    public void StackedSeriesRefusesMismatchedPerAxisOffsets()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var error = Assert.Throws<ArgumentException>(() => StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Ncpv1 vs. Ncpv0 | fit=power +x10 +y100",
            ["set1"] = "Omega",
            ["title2"] = "Ncpv1 vs. Ncpv0 | fit=power +10",
            ["set2"] = "Alpha"
        }));
        Assert.Contains("same fit", error.Message);
        Assert.Contains("+x10 +y100", error.Message);
        Assert.Contains("+10", error.Message);
    }

    private static CurveTransform TransformFor(string mode, double a) => mode switch
    {
        "signed-x" => CurveTransform.SignedLogX(a),
        "signed-y" => CurveTransform.SignedLogY(a),
        "signed-xy" => CurveTransform.SignedLogXY(a),
        "unsigned-x" => CurveTransform.UnsignedLogX(a),
        "unsigned-y" => CurveTransform.UnsignedLogY(a),
        "unsigned-xy" => CurveTransform.UnsignedLogXY(a),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
    };

    private static (double X, double Y) SamplePoint(string mode) => mode.Contains("xy") ? (1.5, 2.0) : (1.5, 2.0);

    private static double ExpectedForward(string mode, double w, double a)
        => mode.StartsWith("unsigned", StringComparison.Ordinal)
            ? ExpectedUnsignedForward(w, a)
            : Math.Sign(w) * Math.Log(1 + Math.Abs(w) / a);

    private static double ExpectedUnsignedForward(double w, double a)
        => w < 0 || w + a <= 0 ? double.NaN : Math.Log(w + a);

    private static double InverseX(CurveTransform transform, double z)
        => transform.InverseX is null ? z : transform.InverseX(z);

    private static double InverseY(CurveTransform transform, double z)
        => transform.InverseY is null ? z : transform.InverseY(z);
}
