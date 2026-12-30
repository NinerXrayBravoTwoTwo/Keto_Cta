using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataMiner.TitleGrammar;
using LinearRegression;

namespace MineReports;

/// <summary>
/// Optional GoldMine log-axis payload. Statistics stay on the default result;
/// this object only carries linearized drawing data, original-unit ticks and
/// tooltip coordinates.
/// </summary>
public static class LogView
{
    public const int BandSteps = ScatterSeries.BandSteps;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public static bool Requested(string? axes) =>
        string.Equals(axes?.Trim(), "log", StringComparison.OrdinalIgnoreCase);

    public static bool CompactTicks(string? compactTicks) =>
        compactTicks is not null
        && (compactTicks.Trim() == "1"
            || compactTicks.Equals("true", StringComparison.OrdinalIgnoreCase)
            || compactTicks.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || compactTicks.Equals("on", StringComparison.OrdinalIgnoreCase));

    public static ScatterLogView ForScatter(string title, ScatterResult series, double level, bool compactTicks)
    {
        ArgumentNullException.ThrowIfNull(series);
        var plan = LogAxisPlan.ForTitle(title);
        if (!plan.Usable)
            return ScatterLogView.Unusable(plan.Message);

        var parsed = TitleLanguage.Parse(title);
        var raw = series.Points.Select(point => (point.Id, point.X, point.Y)).ToList();
        var regression = FitLibrary.Fit(raw, parsed.Fit);
        var linearized = regression.Residuals();
        var original = parsed.Fit.Model == FitModel.Linear
            ? series.Points.Select(point => (point.X, point.Y)).ToArray()
            : regression.CurveResiduals().Select(point => (point.X, point.Y)).ToArray();

        var points = new List<LogScatterPoint>(linearized.Count);
        var residuals = new List<LogResidualPoint>(linearized.Count);
        for (var i = 0; i < linearized.Count; i++)
        {
            var row = linearized[i];
            var id = i < series.Points.Count ? series.Points[i].Id : "";
            var plottedX = plan.X.Plot(row.X, original: i < original.Length ? original[i].X : row.X);
            var plottedY = plan.Y.Plot(row.Y, original: i < original.Length ? original[i].Y : row.Y);
            var tooltipX = plan.X.Tooltip(plottedX, i < original.Length ? original[i].X : row.X);
            var tooltipY = plan.Y.Tooltip(plottedY, i < original.Length ? original[i].Y : row.Y);
            points.Add(new LogScatterPoint(id, Finite(plottedX), Finite(plottedY), Finite(tooltipX), Finite(tooltipY)));
            residuals.Add(new LogResidualPoint(
                id,
                Finite(plottedX),
                Finite(tooltipX),
                Finite(row.Standardized),
                Finite(row.Studentized)));
        }

        var xs = linearized.Select(point => point.X).Where(double.IsFinite).ToArray();
        IReadOnlyList<ScatterBandPoint>? mean = null;
        IReadOnlyList<ScatterBandPoint>? prediction = null;
        IReadOnlyList<LogXy>? line = null;
        if (xs.Length >= 2)
        {
            var minX = xs.Min();
            var maxX = xs.Max();
            var meanRows = new ScatterBandPoint[BandSteps];
            var predictionRows = new ScatterBandPoint[BandSteps];
            var lineRows = new LogXy[BandSteps];
            for (var i = 0; i < BandSteps; i++)
            {
                var z = minX + (maxX - minX) * i / (BandSteps - 1d);
                var meanInterval = regression.MeanResponseInterval(z, level);
                var predictionInterval = regression.PredictionInterval(z, level);
                meanRows[i] = Band(z, meanInterval);
                predictionRows[i] = Band(z, predictionInterval);
                lineRows[i] = new LogXy(Finite(z), Finite(meanInterval.Fit));
            }

            mean = meanRows;
            prediction = predictionRows;
            line = lineRows;
        }

        var xCoords = new List<double>();
        var yCoords = new List<double>();
        foreach (var point in points)
        {
            AddFinite(xCoords, point.X);
            AddFinite(yCoords, point.Y);
        }

        if (line is not null)
        {
            foreach (var point in line)
            {
                AddFinite(xCoords, point.X);
                AddFinite(yCoords, point.Y);
            }
        }

        CollectBand(mean, xCoords, yCoords);
        CollectBand(prediction, xCoords, yCoords);

        return new ScatterLogView(
            true,
            null,
            plan.X.ToAxis(xCoords, compactTicks),
            plan.Y.ToAxis(yCoords, compactTicks),
            points,
            line,
            mean,
            prediction,
            residuals);
    }

    public static StackedLogView ForStacked(
        StackedRegressionResult original,
        IReadOnlyList<StackedSeries.LevelSpec> levels,
        double confidence,
        bool pair,
        bool compactTicks)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(levels);

        LogAxisPlan? shared = null;
        foreach (var level in levels)
        {
            var plan = LogAxisPlan.ForTitle(level.Title);
            if (shared is null)
                shared = plan;
            else if (!shared.SameTransforms(plan))
            {
                return StackedLogView.Unusable(
                    "Log scale axes need the same transform on each axis. These levels do not agree, so the default view is shown.");
            }
        }

        shared ??= LogAxisPlan.ForTitle(levels[0].Title);
        if (!shared.Usable)
            return StackedLogView.Unusable(shared.Message);

        var inputs = new List<StackedLevelInput>(original.Levels.Count);
        var originalByZ = original.Levels.ToDictionary(level => level.Z);
        foreach (var level in original.Levels)
        {
            var transformed = new List<(string id, double x, double y)>();
            foreach (var point in level.Points)
            {
                var x = shared.X.ForwardOriginal(point.X);
                var y = shared.Y.ForwardOriginal(point.Y);
                if (!double.IsFinite(x) || !double.IsFinite(y))
                    continue;
                transformed.Add((point.Id ?? "", x, y));
            }

            inputs.Add(StackedLevelInput.WithIds(level.Z, level.Label, transformed));
        }

        var fitted = StackedRegression.Fit(inputs, confidence);
        var logLevels = new List<StackedLogLevel>(fitted.Levels.Count);
        var xCoords = new List<double>();
        var yCoords = new List<double>();
        foreach (var level in fitted.Levels)
        {
            IReadOnlyList<StackedObservedPoint> sourcePoints = [];
            if (originalByZ.TryGetValue(level.Z, out var source) && source.Points is not null)
                sourcePoints = source.Points;
            var points = new List<StackedLogPoint>(level.Points.Count);
            foreach (var point in level.Points)
            {
                points.Add(new StackedLogPoint(point.Id, Finite(point.X), Finite(point.Y), null, null));
                AddFinite(xCoords, point.X);
                AddFinite(yCoords, point.Y);
            }

            MatchOriginals(points, sourcePoints, shared);
            foreach (var sample in level.Line)
            {
                AddFinite(xCoords, sample.X);
                AddFinite(yCoords, sample.YHat);
                AddFinite(yCoords, sample.MeanLower);
                AddFinite(yCoords, sample.MeanUpper);
                AddFinite(yCoords, sample.PredictionLower);
                AddFinite(yCoords, sample.PredictionUpper);
            }

            logLevels.Add(new StackedLogLevel(
                level.Z,
                level.Label,
                points,
                level.Line.Select(sample => new StackedLogLinePoint(
                    Finite(sample.X),
                    Finite(sample.YHat),
                    Finite(sample.MeanLower),
                    Finite(sample.MeanUpper),
                    Finite(sample.PredictionLower),
                    Finite(sample.PredictionUpper),
                    sample.InRange)).ToArray()));
        }

        var displacements = new List<StackedLogDisplacement>();
        if (pair)
        {
            foreach (var row in original.Displacements)
            {
                var x0 = shared.X.ForwardOriginal(row.X0);
                var y0 = shared.Y.ForwardOriginal(row.Y0);
                var x1 = shared.X.ForwardOriginal(row.X1);
                var y1 = shared.Y.ForwardOriginal(row.Y1);
                if (!double.IsFinite(x0) || !double.IsFinite(y0) || !double.IsFinite(x1) || !double.IsFinite(y1))
                    continue;
                displacements.Add(new StackedLogDisplacement(
                    row.Id,
                    row.FromZ,
                    row.ToZ,
                    Finite(x0),
                    Finite(y0),
                    Finite(x1),
                    Finite(y1),
                    Finite(shared.X.Tooltip(x0, row.X0)),
                    Finite(shared.Y.Tooltip(y0, row.Y0)),
                    Finite(shared.X.Tooltip(x1, row.X1)),
                    Finite(shared.Y.Tooltip(y1, row.Y1))));
                AddFinite(xCoords, x0);
                AddFinite(xCoords, x1);
                AddFinite(yCoords, y0);
                AddFinite(yCoords, y1);
            }
        }

        return new StackedLogView(
            true,
            null,
            shared.X.ToAxis(xCoords, compactTicks),
            shared.Y.ToAxis(yCoords, compactTicks),
            logLevels,
            displacements);
    }

    public static string Attach(string json, StackedLogView logView)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(logView);
        using var document = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                writer.WritePropertyName(property.Name);
                property.Value.WriteTo(writer);
            }

            writer.WritePropertyName("logView");
            JsonSerializer.Serialize(writer, logView, JsonOptions);
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void MatchOriginals(List<StackedLogPoint> points, IReadOnlyList<StackedObservedPoint> source, LogAxisPlan plan)
    {
        var unused = source.ToList();
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            StackedObservedPoint match = default;
            var found = false;
            if (!string.IsNullOrEmpty(point.Id))
            {
                var index = unused.FindIndex(item => item.Id == point.Id);
                if (index >= 0)
                {
                    match = unused[index];
                    unused.RemoveAt(index);
                    found = true;
                }
            }

            if (!found && unused.Count > 0)
            {
                match = unused[0];
                unused.RemoveAt(0);
                found = true;
            }

            if (!found)
                continue;

            var originalX = match.X;
            var originalY = match.Y;
            var plottedX = point.X ?? plan.X.ForwardOriginal(originalX);
            var plottedY = point.Y ?? plan.Y.ForwardOriginal(originalY);
            points[i] = point with
            {
                OriginalX = Finite(plan.X.Tooltip(plottedX, originalX)),
                OriginalY = Finite(plan.Y.Tooltip(plottedY, originalY))
            };
        }
    }

    private static ScatterBandPoint Band(double x, (double Fit, double Lower, double Upper) interval) =>
        new(x, interval.Fit, interval.Lower, interval.Upper);

    private static void CollectBand(IReadOnlyList<ScatterBandPoint>? band, List<double> xs, List<double> ys)
    {
        if (band is null)
            return;
        foreach (var row in band)
        {
            AddFinite(xs, row.X);
            AddFinite(ys, row.Fit);
            AddFinite(ys, row.Lower);
            AddFinite(ys, row.Upper);
        }
    }

    private static void AddFinite(List<double> values, double? value)
    {
        if (value is double number && double.IsFinite(number))
            values.Add(number);
    }

    private static double? Finite(double value) => double.IsFinite(value) ? value : null;
}

public sealed class LogAxisPlan
{
    public required LogAxisSide X { get; init; }
    public required LogAxisSide Y { get; init; }
    public required bool Usable { get; init; }
    public required string? Message { get; init; }

    public bool SameTransforms(LogAxisPlan other) =>
        X.Kind == other.X.Kind
        && Y.Kind == other.Y.Kind
        && X.Offset == other.X.Offset
        && Y.Offset == other.Y.Offset
        && X.TransformName == other.X.TransformName
        && Y.TransformName == other.Y.TransformName;

    public static LogAxisPlan ForTitle(string title)
    {
        if (!TitleLanguage.TryParse(title, out var parsed, out _) || parsed is null)
        {
            return new LogAxisPlan
            {
                X = LogAxisSide.Identity("x"),
                Y = LogAxisSide.Identity("y"),
                Usable = false,
                Message = "Log scale axes need a parsed title."
            };
        }

        var x = Side(parsed, parsed.Regressor, parsed.CanonicalRegressor, xAxis: true);
        var y = Side(parsed, parsed.Dependent, parsed.CanonicalDependent, xAxis: false);
        var usable = x.Kind != LogAxisKind.Identity || y.Kind != LogAxisKind.Identity;
        return new LogAxisPlan
        {
            X = x,
            Y = y,
            Usable = usable,
            Message = usable ? null : "Nothing on this chart uses a log transform, so the default axes are shown."
        };
    }

    private static LogAxisSide Side(ParsedTitle parsed, TitleSide side, string canonical, bool xAxis)
    {
        if (TryWholeLn(side, out var inner))
        {
            var transform = xAxis ? CurveTransform.UnsignedLogX(1) : CurveTransform.UnsignedLogY(1);
            return LogAxisSide.Logged(
                LogAxisKind.Absolute,
                1,
                xAxis ? "absolute-log-x" : "absolute-log-y",
                $"|{inner}| (Log scale, absolute value)",
                LogAxisScale.FromTransform(transform, xAxis, LogAxisKind.Absolute, 1),
                alreadyPlotted: true,
                absoluteTooltip: true);
        }

        var fit = parsed.Fit;
        var logsX = fit.Model is FitModel.Log or FitModel.Power;
        var logsY = fit.Model is FitModel.Exp or FitModel.Power;
        if ((xAxis && !logsX) || (!xAxis && !logsY))
            return LogAxisSide.Identity(canonical);

        var curve = FitLibrary.Curve(fit);
        LogAxisKind kind;
        double? offset = xAxis ? fit.OffsetX : fit.OffsetY;
        string transformName;
        string axisTitle;
        if (offset is double a)
        {
            kind = fit.Unsigned ? LogAxisKind.Unsigned : LogAxisKind.Signed;
            transformName = fit.Unsigned
                ? (xAxis ? CurveTransform.UnsignedLogX(a) : CurveTransform.UnsignedLogY(a)).Name
                : (xAxis ? CurveTransform.SignedLogX(a) : CurveTransform.SignedLogY(a)).Name;
            var mode = fit.Unsigned ? "unsigned" : "signed";
            axisTitle = $"{canonical} (Log scale, {mode} +{FitModifiers.FormatOffset(a)})";
        }
        else
        {
            kind = LogAxisKind.Standard;
            offset = null;
            transformName = curve.Name;
            axisTitle = $"{canonical} (Log scale)";
        }

        return LogAxisSide.Logged(
            kind,
            offset,
            transformName,
            axisTitle,
            LogAxisScale.FromTransform(curve, xAxis, kind, offset),
            alreadyPlotted: false,
            absoluteTooltip: false);
    }

    public static bool TryWholeLn(TitleSide side, out string inner)
    {
        inner = "";
        if (side is not ExprSide expr)
            return false;
        var node = Unwrap(expr.Expression);
        if (node is not CallExpr call)
            return false;
        var name = call.CanonicalName ?? call.RawName;
        if (!name.Equals("Ln", StringComparison.OrdinalIgnoreCase) || call.Arguments.Count != 1)
            return false;
        inner = CanonicalPrinter.PrintExpr(call.Arguments[0]);
        return true;
    }

    private static TitleExpr Unwrap(TitleExpr expr) =>
        expr is GroupExpr group ? Unwrap(group.Inner) : expr;
}

public sealed class LogAxisSide
{
    public required LogAxisKind Kind { get; init; }
    public required double? Offset { get; init; }
    public required string TransformName { get; init; }
    public required string Title { get; init; }
    public required bool AlreadyPlotted { get; init; }
    public required bool AbsoluteTooltip { get; init; }
    public LogAxisScale? Scale { get; init; }

    public static LogAxisSide Identity(string title) => new()
    {
        Kind = LogAxisKind.Identity,
        Offset = null,
        TransformName = "Linear",
        Title = title,
        AlreadyPlotted = true,
        AbsoluteTooltip = false
    };

    public static LogAxisSide Logged(
        LogAxisKind kind,
        double? offset,
        string transformName,
        string title,
        LogAxisScale scale,
        bool alreadyPlotted,
        bool absoluteTooltip) => new()
    {
        Kind = kind,
        Offset = offset,
        TransformName = transformName,
        Title = title,
        Scale = scale,
        AlreadyPlotted = alreadyPlotted,
        AbsoluteTooltip = absoluteTooltip
    };

    /// <summary>
    /// Residual X/Y are already linearized. Original-unit stacked points still
    /// need the forward transform, except title Ln(...) which is already plotted.
    /// </summary>
    public double Plot(double linearized, double original) =>
        Kind == LogAxisKind.Identity || AlreadyPlotted ? original : linearized;

    public double ForwardOriginal(double original)
    {
        if (Kind == LogAxisKind.Identity || AlreadyPlotted)
            return original;
        return Scale!.Forward(original);
    }

    public double InversePlot(double plotted)
    {
        if (Kind == LogAxisKind.Identity || AlreadyPlotted || Scale is null)
            return plotted;
        return Scale.Inverse(plotted);
    }

    public double Tooltip(double plotted, double original)
    {
        if (AbsoluteTooltip && Scale is not null && double.IsFinite(plotted))
            return Scale.Inverse(plotted);
        return original;
    }

    public LogAxis? ToAxis(IReadOnlyList<double> coordinates, bool compactTicks)
    {
        if (Kind == LogAxisKind.Identity || Scale is null)
            return null;

        var finite = coordinates.Where(double.IsFinite).ToArray();
        double min;
        double max;
        if (finite.Length == 0)
        {
            min = -0.5;
            max = 0.5;
        }
        else
        {
            min = finite.Min();
            max = finite.Max();
            if (min == max)
            {
                min -= 0.5;
                max += 0.5;
            }
            else
            {
                var pad = 0.05 * (max - min);
                min -= pad;
                max += pad;
            }
        }

        var ticks = LogAxisTicks.Generate(Scale, min, max, compactTicks);
        return new LogAxis(TransformName, Offset, Title, min, max, ticks);
    }
}

public sealed record LogAxis(
    string Transform,
    double? Offset,
    string Title,
    double Min,
    double Max,
    IReadOnlyList<LogTick> Ticks);

public sealed record LogXy(double? X, double? Y);

public sealed record LogScatterPoint(string Id, double? X, double? Y, double? OriginalX, double? OriginalY);

public sealed record LogResidualPoint(
    string Id,
    double? X,
    double? OriginalX,
    double? Standardized,
    double? Studentized);

public sealed record ScatterLogView(
    bool Usable,
    string? Message,
    LogAxis? XAxis,
    LogAxis? YAxis,
    IReadOnlyList<LogScatterPoint>? Points,
    IReadOnlyList<LogXy>? FitLine,
    IReadOnlyList<ScatterBandPoint>? MeanBand,
    IReadOnlyList<ScatterBandPoint>? PredictionBand,
    IReadOnlyList<LogResidualPoint>? Residuals)
{
    public static ScatterLogView Unusable(string? message) =>
        new(false, message, null, null, null, null, null, null, null);
}

public sealed record StackedLogPoint(string? Id, double? X, double? Y, double? OriginalX, double? OriginalY);

public sealed record StackedLogLinePoint(
    double? X,
    double? YHat,
    double? MeanLower,
    double? MeanUpper,
    double? PredictionLower,
    double? PredictionUpper,
    bool InRange);

public sealed record StackedLogLevel(
    double Z,
    string? Label,
    IReadOnlyList<StackedLogPoint> Points,
    IReadOnlyList<StackedLogLinePoint> Line);

public sealed record StackedLogDisplacement(
    string? Id,
    double FromZ,
    double ToZ,
    double? X0,
    double? Y0,
    double? X1,
    double? Y1,
    double? OriginalX0,
    double? OriginalY0,
    double? OriginalX1,
    double? OriginalY1);

public sealed record StackedLogView(
    bool Usable,
    string? Message,
    LogAxis? XAxis,
    LogAxis? YAxis,
    IReadOnlyList<StackedLogLevel>? Levels,
    IReadOnlyList<StackedLogDisplacement>? Displacements)
{
    public static StackedLogView Unusable(string? message) =>
        new(false, message, null, null, null, null);
}
