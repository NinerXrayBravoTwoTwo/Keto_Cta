using DataMiner;
using Keto_Cta;
using LinearRegression;
using MineReports;

namespace KetoCtaTest;

public class CurveFitScatterTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Theory]
    [InlineData("Cac1 vs. Cac0 | fit=exp", CurveFit.Exponential)]
    [InlineData("Cac1 vs. Cac0 | fit=power", CurveFit.Power)]
    [InlineData("Cac1 vs. Cac0 | fit=log", CurveFit.Logarithmic)]
    public void CurveDustMatchesTheLibrary(string title, CurveFit curve)
    {
        var miner = new GoldMiner(Quant, Qangio);
        var dust = miner.AuDust(SetName.Omega, title);
        Assert.NotNull(dust);

        var points = miner.Omega
            .Select(subject => (subject.Id, x: subject.Get("Cac", 0), y: subject.Get("Cac", 1)))
            .Where(point => double.IsFinite(point.x) && double.IsFinite(point.y))
            .ToList();
        var library = new RegressionPvalue(points, curve, OutOfDomainPoints.Drop);

        Assert.Equal(library.N, dust!.Regression.N);
        Assert.Equal(library.ExcludedPointCount, dust.Regression.ExcludedPointCount);
        Assert.Equal(library.Slope, dust.Regression.Slope);
        Assert.Equal(library.YIntercept, dust.Regression.YIntercept);
        Assert.Equal(library.CurveB, dust.Regression.CurveB);
        Assert.Equal(library.CurveM, dust.Regression.CurveM);
        Assert.Equal(library.PValue, dust.Regression.PValue);
        Assert.True(dust.Regression.N < points.Count);
    }

    [Fact]
    public void ScatterPlotsOriginalPointsAndMatchesTheLibraryCurve()
    {
        var miner = new GoldMiner(Quant, Qangio);
        const string title = "Cac1 vs. Cac0 | fit=exp";
        var series = ScatterSeries.Build(miner, title, "Omega");
        var dust = miner.AuDust(SetName.Omega, title);
        Assert.NotNull(dust);

        Assert.Equal("exp", series.Model);
        Assert.Equal((int)dust!.Regression.N, series.Fit.N);
        Assert.Equal(dust.Regression.Slope, series.Fit.Slope);
        Assert.NotNull(series.FitCurve);
        Assert.True(series.FitCurve!.Count >= 2);

        var raw = series.Points.Select(point => (point.Id, point.X, point.Y)).ToList();
        var library = new RegressionPvalue(raw, CurveFit.Exponential, OutOfDomainPoints.Drop);
        Assert.Equal(library.N, series.Points.Count);
        Assert.Equal(library.CurveResiduals().Select(point => point.X), series.Points.Select(point => point.X));
        Assert.Equal(library.CurveResiduals().Select(point => point.Y), series.Points.Select(point => point.Y));
        Assert.Equal(library.PredictY(series.FitCurve[0].X), series.FitCurve[0].Fit);
    }

    [Fact]
    public void LinearTitleStillMatchesTheUnsuffixedFit()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var plain = miner.AuDust(SetName.Beta, "Ln(Ncpv1) vs. Ln(Cac0)");
        var linear = miner.AuDust(SetName.Beta, "Ln(Ncpv1) vs. Ln(Cac0) | fit=linear");
        Assert.NotNull(plain);
        Assert.NotNull(linear);
        Assert.Equal(plain!.Regression.Slope, linear!.Regression.Slope);
        Assert.Equal(plain.Regression.N, linear.Regression.N);
        Assert.Equal(CurveFit.Linear, linear.Regression.Curve);
    }
}
