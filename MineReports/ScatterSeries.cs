using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;

namespace MineReports;

/// <summary>
/// One regression the way the console <c>title</c> command prints it:
/// <see cref="GoldMiner.AuDust"/> for the set, then that dust's points and fit.
/// </summary>
public static class ScatterSeries
{
    public const int BandSteps = 50;

    public static ScatterResult Build(GoldMiner miner, string title, string setName, double level = 0.95, bool includeLogView = false, bool compactTicks = false, int extraParameters = 0, string? kMark = null, bool recomputed = false, string? recomputedNote = null)
    {
        ArgumentNullException.ThrowIfNull(miner);
        var chartTitle = (title ?? "").Trim();
        if (chartTitle.Length == 0)
            throw new ArgumentException("Enter a chart title, for example Ln(Ncpv1) vs. Ln(Cac0).");
        if (!double.IsFinite(level) || level <= 0 || level >= 1)
            throw new ArgumentException("Confidence level must be between 0 and 1.");

        if (!Enum.TryParse<SetName>((setName ?? "").Trim(), ignoreCase: true, out var set))
            throw new ArgumentException($"Unknown set '{setName}'. Use {string.Join(", ", Enum.GetNames<SetName>())}.");

        Dust? dust;
        try
        {
            dust = miner.AuDust(set, chartTitle);
        }
        catch (ArgumentException ex)
        {
            throw new ArgumentException($"No regression for '{chartTitle}' in {set}. {ex.Message}", ex);
        }

        if (dust is null)
            throw new ArgumentException($"No regression for '{chartTitle}' in {set}. The title needs the form 'Y vs. X' and at least 3 finite points.");

        var regression = dust.Regression;
        var parsed = TitleLanguage.Parse(chartTitle);
        var fit = parsed.Fit;
        var ids = regression.IdPoints.ToArray();
        var points = PlotPoints(regression, ids);
        var labels = AxisLabels(chartTitle);
        // A fresh regression from the plotted points. Add/Dec would change the sums and leave DataPoints behind.
        var fromPoints = FitFromPoints(points, fit);
        var slopeInterval = fromPoints.ConfidenceIntervalPlus(level);
        var interceptInterval = fromPoints.InterceptConfidenceInterval(level);
        var (meanBand, predictionBand) = Intervals(fromPoints, level);
        var residuals = ResidualRows(points.Select(point => point.Id).ToArray(), fromPoints);

        var result = new ScatterResult(
            chartTitle,
            set.ToString(),
            labels.X,
            labels.Y,
            points,
            new ScatterFit(
                Finite(regression.Slope),
                Finite(regression.YIntercept),
                Finite(regression.RSquared),
                Finite(regression.PValue),
                (int)regression.N,
                Finite(fromPoints.SlopeStandardError),
                Finite(slopeInterval.Lower),
                Finite(slopeInterval.Upper),
                Finite(fromPoints.InterceptStandardError),
                Finite(interceptInterval.Lower),
                Finite(interceptInterval.Upper),
                Finite(fromPoints.InterceptPValue),
                Finite(fromPoints.AdjustedRSquared),
                Finite(fromPoints.ResidualStandardError),
                Finite(fromPoints.RootMeanSquareError),
                regression.LogLikelihood,
                regression.Aicc(extraParameters),
                regression.Bic(extraParameters),
                extraParameters,
                3 + extraParameters,
                kMark,
                recomputed,
                recomputedNote),
            level,
            meanBand,
            predictionBand,
            residuals,
            FitModifiers.ModelName(fit.Model),
            FitCurve(fromPoints),
            FitModifiers.Decoration(fit));
        return includeLogView ? result with { LogView = LogView.ForScatter(chartTitle, result, level, compactTicks) } : result;
    }

    /// <summary>
    /// Pairwise slope tests for the plotted series, from <see cref="SlopeComparisons.CompareSlopes(IEnumerable{RegressionPvalue}, double, SlopeVariancePooling, PValueAdjustment)"/>.
    /// Pooling and adjustment stay at the library defaults (pairwise variance, no multiple-testing adjustment).
    /// The confidence level is the chart's, so the interval matches the bands.
    /// Every scatter fit is linear, so the slopes are in one space; a mismatched curve is the library's exception.
    /// </summary>
    public static ScatterSlopeReport Compare(GoldMiner miner, IReadOnlyList<(string Title, string Set)> series, double level = 0.95)
    {
        ArgumentNullException.ThrowIfNull(miner);
        ArgumentNullException.ThrowIfNull(series);
        if (series.Count is < 2 or > 3)
            throw new ArgumentException("Slope comparisons need two or three series.");

        var plotted = series.Select(item => Build(miner, item.Title, item.Set, level)).ToArray();
        RequireSameModel(plotted.Select(item => item.Title));
        var fits = plotted
            .Select(item => FitFromPoints(item.Points, TitleLanguage.Parse(item.Title).Fit))
            .ToArray();
        var compared = SlopeComparisons.CompareSlopes(fits, level);
        return ToReport(compared, plotted.Select(item => (item.Title, item.Set)).ToArray(), level);
    }

    /// <summary>
    /// The page's slope-comparison payload. Non-finite library numbers become null, which the page shows as NaN.
    /// Adjusted p-values are not copied.
    /// </summary>
    public static ScatterSlopeReport ToReport(
        SlopeComparisonResult compared,
        IReadOnlyList<(string Title, string Set)> series,
        double level)
    {
        ArgumentNullException.ThrowIfNull(compared);
        ArgumentNullException.ThrowIfNull(series);
        return new ScatterSlopeReport(
            level,
            compared.Pooling.ToString(),
            compared.Adjustment.ToString(),
            series.Count,
            compared.Pairwise.Select(pair =>
            {
                var left = series[pair.IndexA];
                var right = series[pair.IndexB];
                return new ScatterSlopePair(
                    pair.IndexA,
                    pair.IndexB,
                    left.Set,
                    left.Title,
                    right.Set,
                    right.Title,
                    Finite(pair.Difference),
                    Finite(pair.StandardError),
                    Finite(pair.TStatistic),
                    Finite(pair.DegreesOfFreedom),
                    Finite(pair.PValue),
                    Finite(pair.CiLower),
                    Finite(pair.CiUpper));
            }).ToArray(),
            new ScatterSlopeHomogeneity(
                Finite(compared.Homogeneity.FStatistic),
                Finite(compared.Homogeneity.Df1),
                Finite(compared.Homogeneity.Df2),
                Finite(compared.Homogeneity.PValue),
                Finite(compared.Homogeneity.CommonSlope),
                compared.Homogeneity.GroupIndices.ToArray()));
    }

    /// <summary>
    /// Diagnostics from a regression built on the plotted points. Ids follow DataPoints order.
    /// </summary>
    public static IReadOnlyList<ScatterResidual> ResidualRows(IReadOnlyList<string> ids, RegressionPvalue regression)
    {
        ArgumentNullException.ThrowIfNull(regression);
        ids ??= [];
        var rows = regression.Curve == CurveFit.Linear ? regression.Residuals() : regression.CurveResiduals();
        return rows
            .Select((point, index) => new ScatterResidual(
                index < ids.Count ? ids[index] : "",
                point.X,
                point.Y,
                Finite(point.Fit),
                Finite(point.Residual),
                Finite(point.Standardized),
                Finite(point.Studentized),
                Finite(point.Leverage),
                Finite(point.CooksDistance)))
            .ToArray();
    }

    /// <summary>
    /// Mean-response and prediction bands at <paramref name="level"/>, sampled at
    /// <see cref="BandSteps"/> x values from min to max. A NaN from the library drops that band.
    /// </summary>
    public static (IReadOnlyList<ScatterBandPoint>? Mean, IReadOnlyList<ScatterBandPoint>? Prediction) Intervals(
        RegressionPvalue regression, double level)
    {
        ArgumentNullException.ThrowIfNull(regression);
        var xs = regression.Curve == CurveFit.Linear
            ? regression.DataPoints.Select(point => point.x).ToArray()
            : regression.CurveResiduals().Select(point => point.X).ToArray();
        if (xs.Length < 2)
            return (null, null);

        var min = xs.Min();
        var max = xs.Max();
        var mean = new ScatterBandPoint[BandSteps];
        var prediction = new ScatterBandPoint[BandSteps];
        var meanOk = true;
        var predictionOk = true;
        for (var i = 0; i < BandSteps; i++)
        {
            var x = min + (max - min) * i / (BandSteps - 1d);
            var meanInterval = regression.Curve == CurveFit.Linear
                ? regression.MeanResponseInterval(x, level)
                : regression.CurveMeanResponseInterval(x, level);
            var predictionInterval = regression.Curve == CurveFit.Linear
                ? regression.PredictionInterval(x, level)
                : regression.CurvePredictionInterval(x, level);
            // Unsigned offset bands can be NaN where z < ln(a). Keep those samples
            // so charts can skip them; dropping the whole band would hide the fit.
            if (regression.Curve == CurveFit.Linear && !IsFinite(meanInterval))
                meanOk = false;
            else
                mean[i] = new ScatterBandPoint(x, meanInterval.Fit, meanInterval.Lower, meanInterval.Upper);
            if (regression.Curve == CurveFit.Linear && !IsFinite(predictionInterval))
                predictionOk = false;
            else
                prediction[i] = new ScatterBandPoint(x, predictionInterval.Fit, predictionInterval.Lower, predictionInterval.Upper);
        }

        return (meanOk ? mean : null, predictionOk ? prediction : null);
    }

    private static bool IsFinite((double Fit, double Lower, double Upper) interval) =>
        double.IsFinite(interval.Fit) && double.IsFinite(interval.Lower) && double.IsFinite(interval.Upper);

    public static (string Y, string X) AxisLabels(string title)
    {
        if (DataMiner.TitleGrammar.TitleLanguage.TryParse(title, out var parsed, out _) && parsed is not null)
            return (parsed.CanonicalDependent, parsed.CanonicalRegressor);

        var parts = Regex.Split(title.Trim(), @"\s+vs\.?\s+", RegexOptions.IgnoreCase);
        if (parts.Length < 2)
            return (title.Trim(), "");
        return (parts[0].Trim(), parts[1].Trim());
    }

    private static void RequireSameModel(IEnumerable<string> titles)
    {
        FitSpec? shared = null;
        foreach (var title in titles)
        {
            var fit = TitleLanguage.Parse(title).Fit;
            if (shared is null)
                shared = fit;
            else if (shared != fit)
                throw new ArgumentException(
                    $"Every scatter series must use the same fit model. '{title}' is {FitModifiers.Describe(fit)}, not {FitModifiers.Describe(shared)}.");
        }
    }

    private static double? Finite(double value) => double.IsFinite(value) ? value : null;

    private static ScatterPoint[] PlotPoints(RegressionPvalue regression, string[] ids)
    {
        if (regression.Curve == CurveFit.Linear)
        {
            return regression.DataPoints
                .Select((point, index) => new ScatterPoint(index < ids.Length ? ids[index] : "", point.x, point.y))
                .ToArray();
        }

        return regression.CurveResiduals()
            .Select((point, index) => new ScatterPoint(index < ids.Length ? ids[index] : "", point.X, point.Y))
            .ToArray();
    }

    private static RegressionPvalue FitFromPoints(IReadOnlyList<ScatterPoint> points, FitSpec fit)
    {
        var raw = points.Select(point => (point.Id, point.X, point.Y)).ToList();
        return FitLibrary.Fit(raw, fit);
    }

    private static IReadOnlyList<ScatterBandPoint>? FitCurve(RegressionPvalue regression)
    {
        if (regression.Curve == CurveFit.Linear)
            return null;

        var xs = regression.CurveResiduals().Select(point => point.X).ToArray();
        if (xs.Length < 2)
            return null;

        var min = xs.Min();
        var max = xs.Max();
        if (min == max)
            return null;

        var curve = new List<ScatterBandPoint>(BandSteps);
        for (var i = 0; i < BandSteps; i++)
        {
            var x = min + (max - min) * i / (BandSteps - 1d);
            var y = regression.PredictY(x);
            if (!double.IsFinite(y))
                continue;
            curve.Add(new ScatterBandPoint(x, y, y, y));
        }

        return curve.Count >= 2 ? curve : null;
    }
}

public sealed record ScatterPoint(string Id, double X, double Y);

public sealed record ScatterFit(
    double? Slope,
    double? Intercept,
    double? RSquared,
    double? P,
    int N,
    double? SlopeStandardError,
    double? SlopeCiLower,
    double? SlopeCiUpper,
    double? InterceptStandardError,
    double? InterceptCiLower,
    double? InterceptCiUpper,
    double? InterceptP,
    double? AdjustedRSquared,
    double? ResidualStandardError,
    double? RootMeanSquareError,
    [property: JsonConverter(typeof(FitStatJsonConverter))]
    double LogLikelihood = double.NaN,
    [property: JsonConverter(typeof(FitStatJsonConverter))]
    double Aicc = double.NaN,
    [property: JsonConverter(typeof(FitStatJsonConverter))]
    double Bic = double.NaN,
    int ExtraParameters = 0,
    int K = 3,
    string? KMark = null,
    bool Recomputed = false,
    string? RecomputedNote = null);

public sealed record ScatterBandPoint(double X, double Fit, double Lower, double Upper);

public sealed record ScatterResidual(
    string Id,
    double X,
    double Y,
    double? Fit,
    double? Residual,
    double? Standardized,
    double? Studentized,
    double? Leverage,
    double? CooksDistance);

public sealed record ScatterSlopePair(
    int IndexA,
    int IndexB,
    string SetA,
    string TitleA,
    string SetB,
    string TitleB,
    double? Difference,
    double? StandardError,
    double? T,
    double? Df,
    double? P,
    double? CiLower,
    double? CiUpper);

public sealed record ScatterSlopeHomogeneity(
    double? F,
    double? Df1,
    double? Df2,
    double? P,
    double? CommonSlope,
    IReadOnlyList<int> GroupIndices);

public sealed record ScatterSlopeReport(
    double Level,
    string Pooling,
    string Adjustment,
    int SeriesCount,
    IReadOnlyList<ScatterSlopePair> Pairs,
    ScatterSlopeHomogeneity Homogeneity);

public sealed record ScatterResult(
    string Title,
    string Set,
    string XLabel,
    string YLabel,
    IReadOnlyList<ScatterPoint> Points,
    ScatterFit Fit,
    double Level,
    IReadOnlyList<ScatterBandPoint>? MeanBand,
    IReadOnlyList<ScatterBandPoint>? PredictionBand,
    IReadOnlyList<ScatterResidual> Residuals,
    string Model = "linear",
    IReadOnlyList<ScatterBandPoint>? FitCurve = null,
    string Decoration = "(x, y)",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ScatterLogView? LogView = null);
