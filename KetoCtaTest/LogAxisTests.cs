using System.Text.Json;
using DataMiner;
using DataMiner.TitleGrammar;
using LinearRegression;
using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class LogAxisTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Fact]
    public void UnsignedTicksFromZeroToOneThousandMatchTheNote()
    {
        var scale = UnsignedScale(1);
        var (min, max) = Pad(scale.Forward(0), scale.Forward(1000));
        var ticks = LogAxisTicks.Generate(scale, min, max, compact: false);
        Assert.Equal(["0", "1", "10", "20", "50", "100", "200", "500", "1000"], Labels(ticks));
        AssertSpacing(ticks, max - min, LogAxisTicks.ScatterSpacing);
        Assert.DoesNotContain(ticks, tick => tick.Label.StartsWith('-'));
    }

    [Fact]
    public void SignedSymmetricTicksKeepMirrorsAndThinTheTwoAndFiveMultiples()
    {
        var scale = SignedScale(1);
        var (min, max) = Pad(scale.Forward(-1000), scale.Forward(1000));
        var ticks = LogAxisTicks.Generate(scale, min, max, compact: false);
        Assert.Equal(["-1000", "-100", "-10", "0", "10", "100", "1000"], Labels(ticks));
        AssertSpacing(ticks, max - min, LogAxisTicks.ScatterSpacing);
    }

    [Fact]
    public void StandardLogTicksCoverHundredthsThroughTen()
    {
        var scale = StandardScale();
        var (min, max) = Pad(scale.Forward(0.01), scale.Forward(10));
        var ticks = LogAxisTicks.Generate(scale, min, max, compact: false);
        Assert.Equal(["0.01", "0.02", "0.05", "0.1", "0.2", "0.5", "1", "2", "5", "10"], Labels(ticks));
        Assert.DoesNotContain(ticks, tick => tick.Label == "0");
        AssertSpacing(ticks, max - min, LogAxisTicks.ScatterSpacing);
    }

    [Fact]
    public void NarrowUnsignedRangeAddsFinerDecimalTicks()
    {
        var scale = UnsignedScale(1);
        var (min, max) = Pad(scale.Forward(310), scale.Forward(390));
        var ticks = LogAxisTicks.Generate(scale, min, max, compact: false);
        Assert.Equal(["310", "320", "330", "340", "350", "360", "370", "380", "390"], Labels(ticks));
        AssertSpacing(ticks, max - min, LogAxisTicks.ScatterSpacing);
    }

    [Fact]
    public void StereoSpacingIsWiderThanScatterSpacing()
    {
        var scale = UnsignedScale(1);
        var scatter = LogAxisTicks.Generate(scale, scale.Forward(0), scale.Forward(1000), compact: false);
        var stereo = LogAxisTicks.Generate(scale, scale.Forward(0), scale.Forward(1000), compact: true);
        Assert.True(stereo.Count <= scatter.Count);
        AssertSpacing(stereo, scale.Forward(1000) - scale.Forward(0), LogAxisTicks.StereoSpacing);
    }

    [Fact]
    public void NegativeOnlySignedAxisKeepsNegativeTicks()
    {
        var scale = SignedScale(1);
        var ticks = LogAxisTicks.Generate(scale, scale.Forward(-1000), scale.Forward(-10), compact: false);
        Assert.NotEmpty(ticks);
        Assert.All(ticks, tick => Assert.StartsWith("-", tick.Label));
        AssertSpacing(ticks, scale.Forward(-10) - scale.Forward(-1000), LogAxisTicks.ScatterSpacing);
    }

    [Fact]
    public void UnsignedAxisBelowTheInverseDomainDrawsNoTicks()
    {
        var scale = UnsignedScale(1);
        var below = Math.Log(1) - 0.4;
        var ticks = LogAxisTicks.Generate(scale, below - 0.2, below, compact: false);
        Assert.Empty(ticks);
    }

    [Fact]
    public void UnsignedAxisStartingBelowLnAStillPlacesZero()
    {
        var scale = UnsignedScale(1);
        var ticks = LogAxisTicks.Generate(scale, Math.Log(1) - 0.3, scale.Forward(100), compact: false);
        Assert.Contains(ticks, tick => tick.Label == "0");
        Assert.DoesNotContain(ticks, tick => tick.Label.StartsWith('-'));
    }

    [Fact]
    public void ConstantAxisStillHonorsSpacing()
    {
        var scale = SignedScale(0.5);
        var z = scale.Forward(0);
        var ticks = LogAxisTicks.Generate(scale, z - 0.5, z + 0.5, compact: false);
        Assert.Contains(ticks, tick => tick.Label == "0");
        AssertSpacing(ticks, 1.0, LogAxisTicks.ScatterSpacing);
    }

    [Fact]
    public void TickPositionsEqualTheLibraryForwardTransform()
    {
        var transform = CurveTransform.UnsignedLogX(1);
        var scale = LogAxisScale.FromTransform(transform, xAxis: true, LogAxisKind.Unsigned, 1);
        var ticks = LogAxisTicks.Generate(scale, transform.X(0), transform.X(100), compact: false);
        foreach (var tick in ticks)
        {
            var original = double.Parse(tick.Label, System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(transform.X(original), tick.Position, 12);
        }
    }

    [Theory]
    [InlineData("Cac1 vs. Cac0 | fit=power", "Power", "Power")]
    [InlineData("Cac1 vs. Cac0 | fit=exp", null, "Exponential")]
    [InlineData("Cac1 vs. Cac0 | fit=log", "Logarithmic", null)]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +0.5", "signed-log-x(a=0.5)", "signed-log-y(a=0.5)")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=exp +1 unsigned", null, "unsigned-log-y(a=1)")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=log +0 unsigned", "unsigned-log-x(a=0)", null)]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +x10 +y100", "signed-log-x(a=10)", "signed-log-y(a=100)")]
    public void FitPlansNameTheLoggedAxes(string title, string? xTransform, string? yTransform)
    {
        var plan = LogAxisPlan.ForTitle(title);
        Assert.True(plan.Usable);
        Assert.Equal(xTransform, plan.X.Kind == LogAxisKind.Identity ? null : plan.X.TransformName);
        Assert.Equal(yTransform, plan.Y.Kind == LogAxisKind.Identity ? null : plan.Y.TransformName);
    }

    [Fact]
    public void UnequalPowerOffsetsUseEachAxisOwnTitleAndOffset()
    {
        var plan = LogAxisPlan.ForTitle("Ncpv1 vs. Ncpv0 | fit=power +x10 +y100");
        Assert.True(plan.Usable);
        Assert.Equal(10, plan.X.Offset);
        Assert.Equal(100, plan.Y.Offset);
        Assert.Equal("signed-log-x(a=10)", plan.X.TransformName);
        Assert.Equal("signed-log-y(a=100)", plan.Y.TransformName);
        Assert.Equal("Ncpv0 (Log scale, signed +10)", plan.X.Title);
        Assert.Equal("Ncpv1 (Log scale, signed +100)", plan.Y.Title);
    }

    [Fact]
    public void WholeSideLnTitlesRelabelAsAbsoluteValues()
    {
        var plan = LogAxisPlan.ForTitle("Ln(Cac1) vs. Ln(Cac0)");
        Assert.True(plan.Usable);
        Assert.Equal("absolute-log-x", plan.X.TransformName);
        Assert.Equal("absolute-log-y", plan.Y.TransformName);
        Assert.Equal("|Cac0| (Log scale, absolute value)", plan.X.Title);
        Assert.Equal("|Cac1| (Log scale, absolute value)", plan.Y.Title);
        Assert.Equal(1, plan.X.Offset);
        Assert.True(plan.X.AlreadyPlotted);
    }

    [Fact]
    public void ParenthesesAroundAWholeSideLnStillRelabel()
    {
        var plan = LogAxisPlan.ForTitle("(Ln(Cac1)) vs. (Ln(Cac0))");
        Assert.Equal("|Cac1| (Log scale, absolute value)", plan.Y.Title);
        Assert.Equal("|Cac0| (Log scale, absolute value)", plan.X.Title);
    }

    [Theory]
    [InlineData("Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv1)")]
    [InlineData("Ln(Cac1) + 2 vs. Cac0")]
    [InlineData("Ln(Cac1)^2 vs. Cac0")]
    public void CompoundLnExpressionsStayUnchanged(string title)
    {
        var plan = LogAxisPlan.ForTitle(title);
        if (title.StartsWith("Ln(Cac1) vs.", StringComparison.Ordinal))
        {
            Assert.Equal(LogAxisKind.Absolute, plan.Y.Kind);
            Assert.Equal(LogAxisKind.Identity, plan.X.Kind);
        }
        else
        {
            Assert.False(plan.Usable);
            Assert.Equal(LogAxisKind.Identity, plan.X.Kind);
            Assert.Equal(LogAxisKind.Identity, plan.Y.Kind);
        }
    }

    [Fact]
    public void LinearTitleWithoutLnCannotUseTheLogView()
    {
        var plan = LogAxisPlan.ForTitle("Cac1 vs. Cac0");
        Assert.False(plan.Usable);
        Assert.Contains("default axes", plan.Message);
    }

    [Fact]
    public void ScatterLogViewMatchesLinearizedLibraryValues()
    {
        var miner = new GoldMiner(Quant, Qangio);
        const string title = "Cac1 vs. Cac0 | fit=power";
        var plain = ScatterSeries.Build(miner, title, "Omega");
        var logged = ScatterSeries.Build(miner, title, "Omega", includeLogView: true);
        Assert.Null(plain.LogView);
        Assert.NotNull(logged.LogView);
        Assert.True(logged.LogView!.Usable);
        Assert.Equal(plain.Fit.Slope, logged.Fit.Slope);
        Assert.Equal(plain.Points.Select(point => point.X), logged.Points.Select(point => point.X));

        var raw = logged.Points.Select(point => (point.Id, point.X, point.Y)).ToList();
        var library = FitLibrary.Fit(raw, TitleLanguage.Parse(title).Fit);
        var residuals = library.Residuals();
        Assert.Equal(residuals.Count, logged.LogView.Points!.Count);
        for (var i = 0; i < residuals.Count; i++)
        {
            Assert.Equal(residuals[i].X, logged.LogView.Points[i].X);
            Assert.Equal(residuals[i].Y, logged.LogView.Points[i].Y);
            Assert.Equal(logged.Points[i].X, logged.LogView.Points[i].OriginalX);
            Assert.Equal(logged.Points[i].Y, logged.LogView.Points[i].OriginalY);
            Assert.Equal(residuals[i].X, logged.LogView.Residuals![i].X);
            Assert.Equal(residuals[i].Standardized, logged.LogView.Residuals[i].Standardized);
            Assert.Equal(library.Residuals()[i].Studentized, logged.LogView.Residuals[i].Studentized);
        }

        var xs = residuals.Select(point => point.X).ToArray();
        var min = xs.Min();
        var max = xs.Max();
        Assert.Equal(ScatterSeries.BandSteps, logged.LogView.MeanBand!.Count);
        for (var i = 0; i < ScatterSeries.BandSteps; i++)
        {
            var z = min + (max - min) * i / (ScatterSeries.BandSteps - 1d);
            var mean = library.MeanResponseInterval(z, logged.Level);
            var prediction = library.PredictionInterval(z, logged.Level);
            Assert.Equal(z, logged.LogView.MeanBand[i].X);
            Assert.Equal(mean.Fit, logged.LogView.MeanBand[i].Fit);
            Assert.Equal(mean.Lower, logged.LogView.MeanBand[i].Lower);
            Assert.Equal(mean.Upper, logged.LogView.MeanBand[i].Upper);
            Assert.Equal(prediction.Lower, logged.LogView.PredictionBand![i].Lower);
            Assert.Equal(mean.Fit, logged.LogView.FitLine![i].Y);
        }

        Assert.Equal("Cac0 (Log scale)", logged.LogView.XAxis!.Title);
        Assert.Equal("Cac1 (Log scale)", logged.LogView.YAxis!.Title);
        Assert.DoesNotContain(logged.LogView.XAxis.Ticks, tick => tick.Label.Contains('e') && tick.Label != "0");
    }

    [Fact]
    public void UnsignedScatterDrawsBandsBelowLnA()
    {
        var miner = new GoldMiner(Quant, Qangio);
        const string title = "Cac1 vs. Cac0 | fit=power +1 unsigned";
        var logged = ScatterSeries.Build(miner, title, "Omega", includeLogView: true);
        Assert.NotNull(logged.LogView?.MeanBand);
        var lnA = CurveTransform.UnsignedLogY(1).Y(0);
        Assert.Contains(logged.LogView!.MeanBand!, row => row.Lower < lnA);
        Assert.Contains(logged.MeanBand!, row => !double.IsFinite(row.Lower) || !double.IsFinite(row.Fit));
    }

    [Fact]
    public void LnScatterKeepsPlottedCoordinatesAndShowsAbsoluteTooltips()
    {
        var miner = new GoldMiner(Quant, Qangio);
        const string title = "Ln(Cac1) vs. Ln(Cac0)";
        var logged = ScatterSeries.Build(miner, title, "Beta", includeLogView: true);
        Assert.True(logged.LogView!.Usable);
        Assert.Equal(logged.Points.Select(point => (double?)point.X), logged.LogView.Points!.Select(point => point.X));
        Assert.Equal(logged.Points.Select(point => (double?)point.Y), logged.LogView!.Points!.Select(point => point.Y));
        var inverse = CurveTransform.UnsignedLogX(1);
        for (var i = 0; i < logged.Points.Count; i++)
        {
            Assert.Equal(inverse.InverseX!(logged.Points[i].X), logged.LogView!.Points![i].OriginalX);
            Assert.Equal("|Cac0| (Log scale, absolute value)", logged.LogView!.XAxis!.Title);
        }
    }

    [Fact]
    public void UnsignedPowerPlusOneMatchesLnTitleCoordinatesAndTicks()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var power = ScatterSeries.Build(miner, "Ncpv1 vs. Ncpv0 | fit=power +1 unsigned", "Omega", includeLogView: true);
        var ln = ScatterSeries.Build(miner, "Ln(Ncpv1) vs. Ln(Ncpv0)", "Omega", includeLogView: true);
        Assert.True(power.LogView!.Usable);
        Assert.True(ln.LogView!.Usable);

        foreach (var point in power.LogView.Points!)
        {
            var match = ln.LogView.Points!.Single(item => item.Id == point.Id);
            Assert.Equal(point.X, match.X);
            Assert.Equal(point.Y, match.Y);
        }

        Assert.Equal(
            power.LogView.XAxis!.Ticks.Select(tick => tick.Position),
            ln.LogView.XAxis!.Ticks.Select(tick => tick.Position));
    }

    [Fact]
    public void StackedLogViewKeepsIdsPairsAndZ()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var query = new Dictionary<string, string?>
        {
            ["title1"] = "Ln(Cac1) vs. Ln(Cac0)",
            ["set1"] = "Beta",
            ["title2"] = "Ln(Cac1) vs. Ln(Cac0)",
            ["set2"] = "Beta",
            ["z1"] = "0",
            ["z2"] = "1",
            ["pair"] = "true",
            ["axes"] = "log",
            ["compactTicks"] = "1"
        };
        using var json = JsonDocument.Parse(StackedSeries.FromQuery(miner, query));
        var logView = json.RootElement.GetProperty("logView");
        Assert.True(logView.GetProperty("usable").GetBoolean());
        Assert.Equal("|Cac0| (Log scale, absolute value)", logView.GetProperty("xAxis").GetProperty("title").GetString());
        var levels = logView.GetProperty("levels");
        Assert.Equal(0, levels[0].GetProperty("z").GetDouble());
        Assert.Equal(1, levels[1].GetProperty("z").GetDouble());
        var defaultIds = json.RootElement.GetProperty("levels")[0].GetProperty("points").EnumerateArray()
            .Select(point => point.GetProperty("id").GetString()).ToArray();
        var logIds = levels[0].GetProperty("points").EnumerateArray()
            .Select(point => point.GetProperty("id").GetString()).ToArray();
        Assert.Equal(defaultIds, logIds);
        Assert.NotEmpty(logView.GetProperty("displacements").EnumerateArray());
        var pair = logView.GetProperty("displacements")[0];
        Assert.Equal(pair.GetProperty("x0").GetDouble(), json.RootElement.GetProperty("displacements")[0].GetProperty("x0").GetDouble());
    }

    [Fact]
    public void StackedDefaultJsonOmitsLogView()
    {
        var miner = new GoldMiner(Quant, Qangio);
        using var json = JsonDocument.Parse(StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv1)",
            ["set1"] = "Beta",
            ["title2"] = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv0)",
            ["set2"] = "Beta"
        }));
        Assert.False(json.RootElement.TryGetProperty("logView", out _));
    }

    [Fact]
    public void DisagreeingStackedTransformsKeepTheDefaultView()
    {
        var miner = new GoldMiner(Quant, Qangio);
        using var json = JsonDocument.Parse(StackedSeries.FromQuery(miner, new Dictionary<string, string?>
        {
            ["title1"] = "Ln(Cac1) vs. Ln(Cac0)",
            ["set1"] = "Beta",
            ["title2"] = "Cac1 vs. Cac0",
            ["set2"] = "Beta",
            ["axes"] = "log"
        }));
        var logView = json.RootElement.GetProperty("logView");
        Assert.False(logView.GetProperty("usable").GetBoolean());
        Assert.Contains("do not agree", logView.GetProperty("message").GetString());
    }

    private static string[] Labels(IReadOnlyList<LogTick> ticks) => ticks.Select(tick => tick.Label).ToArray();

    private static void AssertSpacing(IReadOnlyList<LogTick> ticks, double span, double fraction)
    {
        var min = fraction * span;
        for (var i = 1; i < ticks.Count; i++)
            Assert.True(ticks[i].Position - ticks[i - 1].Position + 1e-12 >= min,
                $"Ticks {ticks[i - 1].Label} and {ticks[i].Label} are closer than {fraction:P0} of the span.");
    }

    private static LogAxisScale UnsignedScale(double a) =>
        LogAxisScale.FromTransform(CurveTransform.UnsignedLogX(a), true, LogAxisKind.Unsigned, a);

    private static LogAxisScale SignedScale(double a) =>
        LogAxisScale.FromTransform(CurveTransform.SignedLogX(a), true, LogAxisKind.Signed, a);

    private static LogAxisScale StandardScale() =>
        LogAxisScale.FromTransform(CurveTransform.For(CurveFit.Logarithmic), true, LogAxisKind.Standard, null);

    private static (double Min, double Max) Pad(double min, double max)
    {
        var pad = 0.05 * (max - min);
        return (min - pad, max + pad);
    }
}
