using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;

namespace MineReports;

/// <summary>
/// Shared offset-profile report. GoldMine and the console both call
/// <see cref="Build"/> so the numbers match. Every statistic comes from
/// <see cref="FitLikelihood"/> or the fitted <see cref="RegressionPvalue"/>.
/// </summary>
public static class OffsetReport
{
    public const double DefaultMinOffset = 1;
    public const double DefaultMaxOffset = 1000;
    public const double DefaultLevel = 0.95;

    public static OffsetReportResult Build(
        GoldMiner miner,
        string title,
        string setName,
        string? axis = null,
        double minOffset = DefaultMinOffset,
        double maxOffset = DefaultMaxOffset)
    {
        ArgumentNullException.ThrowIfNull(miner);
        var chartTitle = (title ?? "").Trim();
        if (chartTitle.Length == 0)
            throw new ArgumentException("Enter a chart title, for example Cac1 vs. Cac0 | fit=exp.");
        if (!Enum.TryParse<SetName>((setName ?? "").Trim(), ignoreCase: true, out var set))
            throw new ArgumentException($"Unknown set '{setName}'. Use {string.Join(", ", Enum.GetNames<SetName>())}.");
        if (!TitleLanguage.TryParse(chartTitle, out var parsed, out var error) || parsed is null)
            throw new ArgumentException(error?.Message ?? $"Could not parse '{chartTitle}'.");
        if (parsed.Fit.Model == FitModel.Linear)
            throw new ArgumentException("A linear title has no offset to profile.");
        if (parsed.IsRank)
            throw new ArgumentException("A rank title has no offset to profile.");

        var choice = ResolveAxis(parsed.Fit, axis);
        var finite = miner.Evaluator.FinitePoints(set, chartTitle)
            ?? throw new ArgumentException($"No finite points for '{chartTitle}' in {set}.");
        if (finite.Count < 3)
            throw new ArgumentException($"No regression for '{chartTitle}' in {set}. The title needs at least 3 finite points.");

        var points = finite.Select(point => (point.x, point.y)).ToList();
        var mode = parsed.Fit.Unsigned ? LogOffsetMode.Unsigned : LogOffsetMode.Signed;
        var report = Profile(points, mode, choice, minOffset, maxOffset);

        var start = miner.AuDust(set, chartTitle);
        var nan = ProfileIsNaN(report);
        var intervalText = IntervalText(report);
        var rangeLimited = RangeLimited(report, minOffset, maxOffset);
        var suggestion = nan ? null : Suggest(miner, set, parsed, choice, report);
        var comparison = suggestion is null ? null : Compare(miner, set, parsed, choice, suggestion);

        return new OffsetReportResult(
            parsed.CanonicalTitle,
            set.ToString(),
            parsed.CanonicalDependent,
            parsed.CanonicalRegressor,
            FitModifiers.ModelName(parsed.Fit.Model),
            parsed.Fit.Unsigned,
            choice.Name,
            AxesFor(parsed.Fit),
            choice.HeldOffset,
            minOffset,
            maxOffset,
            FitLikelihood.DefaultOffsetGridCount,
            DefaultLevel,
            start is null ? finite.Count : (int)start.N,
            report.BestOffset,
            report.BestLogLikelihood,
            report.IntervalLower,
            report.IntervalUpper,
            intervalText,
            report.LinearLimitLogLikelihood,
            report.PlainLogLogLikelihood,
            report.IntervalReachesLinearLimit,
            report.IntervalReachesPlainLogLimit,
            rangeLimited.Best,
            rangeLimited.Interval,
            nan,
            nan ? "The profile has no valid result on one common point set." : null,
            "The interval is approximate near a boundary.",
            report.Points.Select(point => new OffsetReportGridRow(point.Offset, point.LogLikelihood)).ToArray(),
            suggestion,
            comparison);
    }

    public static OffsetProfileReport Profile(
        IReadOnlyList<(double x, double y)> points,
        LogOffsetMode mode,
        LogOffsetProfileAxis axis,
        double minOffset,
        double maxOffset,
        double? fixedOtherOffset,
        bool otherAxisIdentity)
        => FitLikelihood.ProfileLogOffset(
            points,
            mode,
            axis,
            minOffset,
            maxOffset,
            FitLikelihood.DefaultOffsetGridCount,
            DefaultLevel,
            fixedOtherOffset,
            otherAxisIdentity,
            OutOfDomainPoints.Drop);

    private static OffsetProfileReport Profile(
        IReadOnlyList<(double x, double y)> points,
        LogOffsetMode mode,
        AxisChoice choice,
        double minOffset,
        double maxOffset)
        => Profile(points, mode, choice.LibraryAxis, minOffset, maxOffset, choice.FixedOtherOffset, choice.OtherAxisIdentity);

    public static IReadOnlyList<string> AxesFor(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        return fit.Model switch
        {
            FitModel.Linear => [],
            FitModel.Log => ["x"],
            FitModel.Exp => ["y"],
            FitModel.Power when !fit.HasOffset => ["shared"],
            FitModel.Power when fit.OffsetX == fit.OffsetY => ["x", "y", "shared"],
            FitModel.Power => ["x", "y"],
            _ => []
        };
    }

    private static AxisChoice ResolveAxis(FitSpec fit, string? axis)
    {
        var allowed = AxesFor(fit);
        var name = string.IsNullOrWhiteSpace(axis) ? allowed[0] : axis.Trim().ToLowerInvariant();
        if (name is "shared" or "a" or "+a")
            name = "shared";
        if (!allowed.Contains(name))
            throw new ArgumentException($"Axis '{axis}' is not available for this title. Use {string.Join(", ", allowed)}.");

        return (fit.Model, name) switch
        {
            (FitModel.Log, "x") => new AxisChoice("x", LogOffsetProfileAxis.X, null, true, null),
            (FitModel.Exp, "y") => new AxisChoice("y", LogOffsetProfileAxis.Y, null, true, null),
            (FitModel.Power, "shared") => new AxisChoice("shared", LogOffsetProfileAxis.X, null, false, null),
            (FitModel.Power, "x") => new AxisChoice("x", LogOffsetProfileAxis.X, Require(fit.OffsetY, "y"), false, fit.OffsetY),
            (FitModel.Power, "y") => new AxisChoice("y", LogOffsetProfileAxis.Y, Require(fit.OffsetX, "x"), false, fit.OffsetX),
            _ => throw new ArgumentException($"Axis '{axis}' is not available for this title.")
        };
    }

    private static double Require(double? value, string axis)
        => value ?? throw new ArgumentException($"Profiling one power axis needs a held {axis} offset. Start from a power title with offsets.");

    private static bool ProfileIsNaN(OffsetProfileReport report)
        => double.IsNaN(report.BestOffset) && double.IsNaN(report.BestLogLikelihood);

    private static string IntervalText(OffsetProfileReport report)
    {
        if (report.IntervalReachesLinearLimit)
            return "indistinguishable from leaving this axis untransformed";
        if (double.IsPositiveInfinity(report.IntervalUpper))
            return "boundary case; the two cutoffs disagree";
        if (double.IsNaN(report.IntervalLower) || double.IsNaN(report.IntervalUpper))
            return "NaN";
        return FitModifiers.FormatOffset(report.IntervalLower) + " to " + FitModifiers.FormatOffset(report.IntervalUpper);
    }

    private static (bool Best, bool Interval) RangeLimited(OffsetProfileReport report, double min, double max)
    {
        var best = OnBoundary(report.BestOffset, min, max);
        var interval = OnBoundary(report.IntervalLower, min, max) || OnBoundary(report.IntervalUpper, min, max);
        return (best, interval);
    }

    private static bool OnBoundary(double value, double min, double max)
        => double.IsFinite(value) && (value == min || value == max);

    private static OffsetSuggestion? Suggest(
        GoldMiner miner,
        SetName set,
        ParsedTitle start,
        AxisChoice choice,
        OffsetProfileReport report)
    {
        string? raw = null;
        var limiting = false;
        if (report.BestOffset == 0)
        {
            raw = PlainLogTitle(start, choice);
            limiting = start.Fit.Model != FitModel.Power;
        }
        else if (double.IsFinite(report.LinearLimitLogLikelihood) &&
                 double.IsFinite(report.BestLogLikelihood) &&
                 report.LinearLimitLogLikelihood > report.BestLogLikelihood)
        {
            raw = LinearLimitTitle(start, choice);
            limiting = true;
        }
        else if (double.IsFinite(report.BestOffset) && report.BestOffset > 0)
        {
            raw = FiniteTitle(start, choice, report.BestOffset);
        }

        if (raw is null)
            return null;
        if (!TitleLanguage.TryParse(raw, out var parsed, out _) || parsed is null)
            return null;

        var dust = miner.AuDust(set, parsed.CanonicalTitle);
        if (dust is null)
            return null;

        if (report.BestOffset == 0 && start.Fit.Model == FitModel.Power)
        {
            if (!Reproduces(dust, report, start, miner, set))
                return null;
        }

        if (!start.Fit.Unsigned)
        {
            var linear = miner.AuDust(set, start.CanonicalBaseTitle);
            if (linear is null)
                return null;
            var delta = FitLikelihood.DeltaAicc(dust.Regression, linear.Regression);
            if (double.IsNaN(delta))
                return null;
        }

        return new OffsetSuggestion(parsed.CanonicalTitle, limiting, dust.Regression.N, dust.Regression.LogLikelihood);
    }

    private static bool Reproduces(Dust suggested, OffsetProfileReport report, ParsedTitle start, GoldMiner miner, SetName set)
    {
        var started = miner.AuDust(set, start.CanonicalTitle);
        if (started is null)
            return false;
        return FitComparison.SameSubjects(suggested.Regression, started.Regression) &&
               suggested.Regression.LogLikelihood == report.BestLogLikelihood;
    }

    internal static OffsetFitComparison Compare(
        GoldMiner miner,
        SetName set,
        ParsedTitle start,
        AxisChoice choice,
        OffsetSuggestion suggestion)
    {
        var suggested = miner.AuDust(set, suggestion.Title)!;
        var limitTitle = LinearLimitTitle(start, choice) ?? start.CanonicalBaseTitle;
        var limit = miner.AuDust(set, limitTitle);
        var extra = suggestion.Limiting ? 0 : 1;
        var suggestedAicc = suggested.Regression.Aicc(extra);
        var suggestedBic = suggested.Regression.Bic(extra);
        if (limit is null)
        {
            return new OffsetFitComparison(
                suggestion.Title,
                extra,
                suggestedAicc,
                suggestedBic,
                limitTitle,
                double.NaN,
                double.NaN,
                double.NaN);
        }

        return new OffsetFitComparison(
            suggestion.Title,
            extra,
            suggestedAicc,
            suggestedBic,
            limit.RegressionName,
            limit.Regression.Aicc(),
            limit.Regression.Bic(),
            FitLikelihood.DeltaAicc(suggested.Regression, limit.Regression, extra, 0));
    }

    private static string? PlainLogTitle(ParsedTitle start, AxisChoice choice)
    {
        var fit = start.Fit;
        if (fit.Model is FitModel.Exp or FitModel.Log)
        {
            return fit.Unsigned
                ? start.CanonicalBaseTitle + " | fit=" + FitModifiers.ModelName(fit.Model) + " +0 unsigned"
                : start.CanonicalBaseTitle + " | fit=" + FitModifiers.ModelName(fit.Model);
        }

        if (fit.Model != FitModel.Power)
            return null;

        var ax = choice.Name == "y" ? fit.OffsetX : 0;
        var ay = choice.Name == "x" ? fit.OffsetY : 0;
        if (choice.Name == "shared")
            return start.CanonicalBaseTitle + " | fit=power +0 unsigned";
        if (ax is null || ay is null)
            return start.CanonicalBaseTitle + " | fit=power +0 unsigned";
        return start.CanonicalBaseTitle + " | fit=power +x" + FitModifiers.FormatOffset(ax.Value) +
               " +y" + FitModifiers.FormatOffset(ay.Value) + " unsigned";
    }

    private static string? LinearLimitTitle(ParsedTitle start, AxisChoice choice)
    {
        var fit = start.Fit;
        if (fit.Model is FitModel.Exp or FitModel.Log)
            return start.CanonicalBaseTitle;
        if (fit.Model != FitModel.Power)
            return null;
        if (choice.Name == "shared")
            return start.CanonicalBaseTitle;
        if (choice.Name == "x")
        {
            if (fit.OffsetY is not double ay)
                return start.CanonicalBaseTitle + " | fit=exp";
            var suffix = " | fit=exp +" + FitModifiers.FormatOffset(ay);
            if (fit.Unsigned)
                suffix += " unsigned";
            return start.CanonicalBaseTitle + suffix;
        }

        if (fit.OffsetX is not double ax)
            return start.CanonicalBaseTitle + " | fit=log";
        var logSuffix = " | fit=log +" + FitModifiers.FormatOffset(ax);
        if (fit.Unsigned)
            logSuffix += " unsigned";
        return start.CanonicalBaseTitle + logSuffix;
    }

    private static string FiniteTitle(ParsedTitle start, AxisChoice choice, double best)
    {
        var fit = start.Fit;
        var written = FitModifiers.FormatOffset(best);
        string suffix;
        if (fit.Model == FitModel.Log)
            suffix = " | fit=log +" + written;
        else if (fit.Model == FitModel.Exp)
            suffix = " | fit=exp +" + written;
        else if (choice.Name == "shared")
            suffix = " | fit=power +" + written;
        else if (choice.Name == "x")
            suffix = " | fit=power +x" + written + " +y" + FitModifiers.FormatOffset(fit.OffsetY ?? best);
        else
            suffix = " | fit=power +x" + FitModifiers.FormatOffset(fit.OffsetX ?? best) + " +y" + written;
        if (fit.Unsigned)
            suffix += " unsigned";
        return start.CanonicalBaseTitle + suffix;
    }

    internal sealed record AxisChoice(
        string Name,
        LogOffsetProfileAxis LibraryAxis,
        double? FixedOtherOffset,
        bool OtherAxisIdentity,
        double? HeldOffset);
}

public sealed record OffsetReportGridRow(
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double Offset,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double LogLikelihood);

public sealed record OffsetSuggestion(string Title, bool Limiting, double N, double LogLikelihood);

public sealed record OffsetFitComparison(
    string SuggestedTitle,
    int ExtraParameters,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double SuggestedAicc,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double SuggestedBic,
    string LimitTitle,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double LimitAicc,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double LimitBic,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double DeltaAicc);

public sealed record OffsetReportResult(
    string Title,
    string Set,
    string Dependent,
    string Regressor,
    string Model,
    bool Unsigned,
    string Axis,
    IReadOnlyList<string> AvailableAxes,
    double? HeldOffset,
    double MinOffset,
    double MaxOffset,
    int GridCount,
    double Level,
    int N,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double BestOffset,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double BestLogLikelihood,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double IntervalLower,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double IntervalUpper,
    string IntervalText,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double LinearLimitLogLikelihood,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double PlainLogLogLikelihood,
    bool IntervalReachesLinearLimit,
    bool IntervalReachesPlainLogLimit,
    bool BestOffsetRangeLimited,
    bool IntervalRangeLimited,
    bool NoCommonPointSet,
    string? NoCommonPointSetMessage,
    string BoundaryNote,
    IReadOnlyList<OffsetReportGridRow> Grid,
    OffsetSuggestion? Suggestion,
    OffsetFitComparison? Comparison);
