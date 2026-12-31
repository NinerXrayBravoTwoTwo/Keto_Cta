using System.Globalization;
using DataMiner;

namespace MineReports;

/// <summary>
/// Plain-text offset report for the console. Numbers come from
/// <see cref="OffsetReport.Build"/>.
/// </summary>
public static class OffsetReportConsole
{
    public static bool TryRunProcess(GoldMiner miner, string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0 || !args[0].Equals("profile", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            var parsed = ParseArgs(args);
            var report = OffsetReport.Build(miner, parsed.Title, parsed.Set, parsed.Axis, parsed.Min, parsed.Max);
            Console.Write(Render(report));
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
        {
            Console.Error.WriteLine(ex.Message);
            exitCode = 1;
        }

        return true;
    }

    public static string RunCommand(GoldMiner miner, string command)
    {
        var parsed = ParseCommand(command);
        var report = OffsetReport.Build(miner, parsed.Title, parsed.Set, parsed.Axis, parsed.Min, parsed.Max);
        return Render(report);
    }

    public static string Render(OffsetReportResult report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var lines = new List<string>
        {
            $"Offset profile: {report.Title} — {report.Set}",
            $"Axis {report.Axis}" + (report.HeldOffset is double held ? $", held offset {FitText(held)}" : ""),
            $"Range {FitText(report.MinOffset)} to {FitText(report.MaxOffset)}, grid {report.GridCount}, level {report.Level.ToString(CultureInfo.InvariantCulture)}",
            $"N {report.N}",
            $"Best offset {FitText(report.BestOffset)}",
            $"Best log likelihood {FitText(report.BestLogLikelihood)}",
            $"Interval {report.IntervalText}",
            $"Linear-limit log likelihood {FitText(report.LinearLimitLogLikelihood)}",
            $"Plain-log log likelihood {FitText(report.PlainLogLogLikelihood)}",
            report.BoundaryNote
        };
        if (report.BestOffsetRangeLimited)
            lines.Add("Best offset is limited by the search range.");
        if (report.IntervalRangeLimited)
            lines.Add("An interval end is limited by the search range.");
        if (report.NoCommonPointSet)
            lines.Add(report.NoCommonPointSetMessage ?? "The profile has no valid result on one common point set.");
        if (report.Suggestion is { } suggestion)
        {
            lines.Add($"Suggested title: {suggestion.Title}");
            lines.Add($"Suggested fit N {suggestion.N}, log likelihood {FitText(suggestion.LogLikelihood)}");
        }
        else if (!report.NoCommonPointSet)
        {
            lines.Add("No suggested title.");
        }

        if (report.Comparison is { } comparison)
        {
            lines.Add($"Suggested AICc {FitText(comparison.SuggestedAicc)}, BIC {FitText(comparison.SuggestedBic)}, extraParameters {comparison.ExtraParameters}");
            lines.Add($"Linear-limit title: {comparison.LimitTitle}");
            lines.Add($"Linear-limit AICc {FitText(comparison.LimitAicc)}, BIC {FitText(comparison.LimitBic)}");
            lines.Add($"ΔAICc (suggested − linear limit) {FitText(comparison.DeltaAicc)}");
        }

        lines.Add("Grid offset, log likelihood");
        foreach (var row in report.Grid)
            lines.Add($"{FitText(row.Offset)}, {FitText(row.LogLikelihood)}");
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    private static string FitText(double value)
    {
        if (double.IsNaN(value)) return "NaN";
        if (double.IsPositiveInfinity(value)) return "Infinity";
        if (double.IsNegativeInfinity(value)) return "-Infinity";
        return value.ToString("G17", CultureInfo.InvariantCulture);
    }

    private static ParsedProfile ParseArgs(string[] args)
    {
        string? set = null;
        string? axis = null;
        var min = OffsetReport.DefaultMinOffset;
        var max = OffsetReport.DefaultMaxOffset;
        string? title = null;
        for (var i = 1; i < args.Length; i++)
        {
            if (args[i] == "--" )
            {
                title = string.Join(" ", args.Skip(i + 1));
                break;
            }

            if (args[i] is "--set" or "-s")
                set = Need(args, ref i, "--set");
            else if (args[i] is "--axis" or "-a")
                axis = Need(args, ref i, "--axis");
            else if (args[i] is "--min")
                min = ParseDouble(Need(args, ref i, "--min"));
            else if (args[i] is "--max")
                max = ParseDouble(Need(args, ref i, "--max"));
            else if (set is null)
                set = args[i];
            else if (axis is null && !args[i].Contains("vs", StringComparison.OrdinalIgnoreCase))
                axis = args[i];
            else
                title = string.Join(" ", args.Skip(i));
        }

        if (string.IsNullOrWhiteSpace(set) || string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Usage: profile --set <set> [--axis x|y|shared] [--min 1] [--max 1000] -- <title>");
        return new ParsedProfile(title.Trim(), set.Trim(), axis, min, max);
    }

    private static ParsedProfile ParseCommand(string command)
    {
        var text = command.Trim();
        if (text.StartsWith("profile", StringComparison.OrdinalIgnoreCase))
            text = text[7..].Trim();
        var split = text.Split([" -- "], 2, StringSplitOptions.None);
        if (split.Length != 2)
            throw new ArgumentException("Use: profile <set> [axis] [min] [max] -- <title>");
        var head = split[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (head.Length == 0)
            throw new ArgumentException("Name a set, for example profile BetaUZeta y -- Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +100");
        var set = head[0];
        string? axis = head.Length > 1 ? head[1] : null;
        var min = head.Length > 2 ? ParseDouble(head[2]) : OffsetReport.DefaultMinOffset;
        var max = head.Length > 3 ? ParseDouble(head[3]) : OffsetReport.DefaultMaxOffset;
        return new ParsedProfile(split[1].Trim(), set, axis, min, max);
    }

    private static string Need(string[] args, ref int i, string name)
    {
        if (i + 1 >= args.Length)
            throw new ArgumentException($"{name} needs a value.");
        return args[++i];
    }

    private static double ParseDouble(string text)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            throw new ArgumentException($"'{text}' is not a number.");
        return value;
    }

    private sealed record ParsedProfile(string Title, string Set, string? Axis, double Min, double Max);
}
