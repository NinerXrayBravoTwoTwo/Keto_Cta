using System.Globalization;
using LinearRegression;

namespace MineReports;

/// <summary>
/// Original-unit tick candidates for a logged GoldMine axis. Positions come
/// from the same library transform as the fit. Labels are ordinary decimals,
/// independent of the offset <c>a</c>.
/// </summary>
public static class LogAxisTicks
{
    public const double ScatterSpacing = 0.08;
    public const double StereoSpacing = 0.15;

    public static IReadOnlyList<LogTick> Generate(LogAxisScale scale, double min, double max, bool compact)
    {
        ArgumentNullException.ThrowIfNull(scale);
        if (!double.IsFinite(min) || !double.IsFinite(max))
            return [];
        if (min > max)
            (min, max) = (max, min);

        var span = max - min;
        if (span <= 0)
            return [];

        if (!TryOriginalRange(scale, min, max, out var wMin, out var wMax))
            return [];

        var spacing = (compact ? StereoSpacing : ScatterSpacing) * span;
        var kept = new List<LogTick>();

        if (scale.AllowsZero)
            TryKeepValue(kept, scale, 0, 0, min, max, spacing);

        var positives = PositiveCandidates(wMin, wMax);
        foreach (var value in positives.Where(item => PriorityOf(item) == 1).OrderByDescending(item => item))
            TryKeepMagnitude(kept, scale, value, 1, min, max, spacing);
        foreach (var value in positives.Where(item => PriorityOf(item) == 2).OrderByDescending(item => item))
            TryKeepMagnitude(kept, scale, value, 2, min, max, spacing);

        if (kept.Count < 3)
            Refine(kept, scale, min, max, spacing, wMin, wMax);

        return kept.OrderBy(tick => tick.Position).ToArray();
    }

    public static string FormatLabel(double value)
    {
        if (value == 0)
            return "0";
        var abs = Math.Abs(value);
        if (abs >= 1e6 || abs < 1e-4)
            return value.ToString("0.###e+0", CultureInfo.InvariantCulture);
        return value.ToString("0.############", CultureInfo.InvariantCulture);
    }

    private static void TryKeepMagnitude(
        List<LogTick> kept,
        LogAxisScale scale,
        double magnitude,
        int priority,
        double min,
        double max,
        double spacing)
    {
        var plus = scale.Forward(magnitude);
        var minus = scale.Signed ? scale.Forward(-magnitude) : double.NaN;
        var plusVisible = InBounds(plus, min, max);
        var minusVisible = scale.Signed && InBounds(minus, min, max);
        if (!plusVisible && !minusVisible)
            return;

        // Pair spacing is judged on the positive side when that tick is visible.
        var judge = plusVisible ? plus : minus;
        if (!FarEnough(kept, judge, spacing))
            return;

        if (plusVisible)
            kept.Add(new LogTick(plus, FormatLabel(magnitude), priority));
        if (minusVisible)
            kept.Add(new LogTick(minus, FormatLabel(-magnitude), priority));
    }

    private static void TryKeepValue(
        List<LogTick> kept,
        LogAxisScale scale,
        double value,
        int priority,
        double min,
        double max,
        double spacing)
    {
        if (!scale.Signed && value < 0)
            return;
        var position = scale.Forward(value);
        if (!InBounds(position, min, max) || !FarEnough(kept, position, spacing))
            return;
        kept.Add(new LogTick(position, FormatLabel(value), priority));
    }

    private static void Refine(
        List<LogTick> kept,
        LogAxisScale scale,
        double min,
        double max,
        double spacing,
        double wMin,
        double wMax)
    {
        var lo = Math.Min(wMin, wMax);
        var hi = Math.Max(wMin, wMax);
        var originalSpan = hi - lo;
        if (!(originalSpan > 0) || !double.IsFinite(originalSpan))
            return;

        var step = Math.Pow(10, Math.Floor(Math.Log10(originalSpan)));
        if (!(step > 0) || !double.IsFinite(step))
            return;

        for (var refinement = 0; refinement < 4 && kept.Count < 3; refinement++)
        {
            var startIndex = Math.Ceiling((lo - step * 1e-9) / step);
            var endIndex = Math.Floor((hi + step * 1e-9) / step);
            for (var index = startIndex; index <= endIndex; index++)
            {
                var value = index * step;
                if (value < lo - step * 1e-9 || value > hi + step * 1e-9)
                    continue;
                TryKeepValue(kept, scale, value, PriorityOf(value), min, max, spacing);
            }

            step /= 10;
            if (!(step > 0) || !double.IsFinite(step))
                break;
        }
    }

    private static List<double> PositiveCandidates(double wMin, double wMax)
    {
        var magMax = Math.Max(Math.Abs(wMin), Math.Abs(wMax));
        if (!(magMax > 0) || !double.IsFinite(magMax))
            magMax = 1;

        var magMin = magMax * 1e-20;
        var originalSpan = Math.Abs(wMax - wMin);
        if (originalSpan > 0)
            magMin = Math.Max(magMin, originalSpan * 1e-8);

        var kMax = (int)Math.Ceiling(Math.Log10(magMax)) + 1;
        var kMin = (int)Math.Floor(Math.Log10(Math.Max(magMin, 1e-300)));
        if (kMax - kMin > 24)
            kMin = kMax - 24;

        var found = new SortedSet<double>();
        for (var k = kMax; k >= kMin; k--)
        {
            var decade = Math.Pow(10, k);
            foreach (var m in new[] { 1d, 2d, 5d })
            {
                var value = m * decade;
                if (value + 1e-15 >= magMin && value <= magMax * 10)
                    found.Add(value);
            }
        }

        return found.ToList();
    }

    private static bool InBounds(double position, double min, double max) =>
        double.IsFinite(position) && position >= min && position <= max;

    private static bool FarEnough(IReadOnlyList<LogTick> kept, double position, double spacing)
    {
        if (!double.IsFinite(position))
            return false;
        foreach (var tick in kept)
        {
            if (Math.Abs(tick.Position - position) < spacing)
                return false;
        }

        return true;
    }

    private static int PriorityOf(double value)
    {
        if (value == 0)
            return 0;
        var abs = Math.Abs(value);
        if (!(abs > 0) || !double.IsFinite(abs))
            return 3;
        var decade = Math.Pow(10, Math.Floor(Math.Log10(abs) + 1e-12));
        var m = abs / decade;
        if (Math.Abs(m - 1) < 1e-8)
            return 1;
        if (Math.Abs(m - 2) < 1e-8 || Math.Abs(m - 5) < 1e-8)
            return 2;
        return 3;
    }

    private static bool TryOriginalRange(LogAxisScale scale, double min, double max, out double wMin, out double wMax)
    {
        wMin = scale.Inverse(min);
        wMax = scale.Inverse(max);
        if (scale.UnsignedDomain)
        {
            if (!double.IsFinite(wMax) && !double.IsFinite(wMin))
                return false;
            if (!double.IsFinite(wMin))
                wMin = 0;
            if (!double.IsFinite(wMax))
                return false;
            return wMax >= 0;
        }

        if (double.IsFinite(wMin) && double.IsFinite(wMax))
            return true;

        // Signed inverses can overflow at extreme padded bounds; fall back to
        // a wide original window so candidate search still runs.
        if (scale.Signed)
        {
            wMin = double.IsFinite(wMin) ? wMin : -1e12;
            wMax = double.IsFinite(wMax) ? wMax : 1e12;
            return true;
        }

        return false;
    }
}

/// <summary>
/// Forward and inverse of one logged axis, taken from <see cref="CurveTransform"/>.
/// </summary>
public sealed class LogAxisScale
{
    public required Func<double, double> Forward { get; init; }
    public required Func<double, double> Inverse { get; init; }
    public required bool Signed { get; init; }
    public required bool UnsignedDomain { get; init; }
    public required bool AllowsZero { get; init; }

    public static LogAxisScale FromTransform(CurveTransform transform, bool xAxis, LogAxisKind kind, double? offset)
    {
        ArgumentNullException.ThrowIfNull(transform);
        var inverse = xAxis ? transform.InverseX : transform.InverseY;
        if (inverse is null)
            throw new ArgumentException("A logged axis needs a library inverse.", nameof(transform));

        var unsignedZero = kind == LogAxisKind.Unsigned && offset is 0;
        return new LogAxisScale
        {
            Forward = xAxis ? transform.X : transform.Y,
            Inverse = inverse,
            Signed = kind == LogAxisKind.Signed,
            UnsignedDomain = kind is LogAxisKind.Unsigned or LogAxisKind.Standard or LogAxisKind.Absolute,
            AllowsZero = kind is LogAxisKind.Signed or LogAxisKind.Absolute
                || (kind == LogAxisKind.Unsigned && !unsignedZero)
        };
    }
}

public enum LogAxisKind
{
    Identity = 0,
    Standard = 1,
    Signed = 2,
    Unsigned = 3,
    Absolute = 4
}

public sealed record LogTick(double Position, string Label, int Priority);
