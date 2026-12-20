using System.Data;
using System.Globalization;
using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;

namespace MineReports;

/// <summary>
/// Several scatter regressions drawn as Z levels. Points come from the same
/// <see cref="ScatterSeries"/> path as <c>/api/scatter</c>. The fit is
/// <see cref="StackedRegression"/> only.
/// </summary>
public static class StackedSeries
{
    public sealed record LevelSpec(int Index, string Title, string Set, string? Label, double? Z);

    public sealed record Request(IReadOnlyList<LevelSpec> Levels, bool Pair, double Confidence);

    public static Request Parse(IReadOnlyDictionary<string, string?> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in query)
        {
            if (string.IsNullOrWhiteSpace(key))
                continue;
            lookup[key.Trim()] = value?.Trim() ?? "";
        }

        var indices = new SortedSet<int>();
        foreach (var key in lookup.Keys)
        {
            if (TryLevelIndex(key, out var index))
                indices.Add(index);
        }

        if (indices.Count == 0)
            throw new ArgumentException("Stacked regression needs at least two levels (title1, set1, title2, set2).");

        var expected = 1;
        foreach (var index in indices)
        {
            if (index < 1)
                throw new ArgumentException("Level numbers start at 1.");
            if (index != expected)
                throw new ArgumentException($"Levels must be numbered from 1 without gaps. Missing level {expected}.");
            expected++;
        }

        if (indices.Count < 2)
            throw new ArgumentException("Stacked regression needs at least two levels (title1, set1, title2, set2).");

        var levels = new List<LevelSpec>(indices.Count);
        foreach (var index in indices)
        {
            if (!lookup.TryGetValue($"title{index}", out var title) || title.Length == 0)
                throw new ArgumentException($"Level {index} needs a title. The form is 'Y vs. X'.");
            if (!lookup.TryGetValue($"set{index}", out var set) || set.Length == 0)
                throw new ArgumentException($"Level {index} needs a set. Use {string.Join(", ", Enum.GetNames<SetName>())}.");

            lookup.TryGetValue($"label{index}", out var label);
            double? z = null;
            if (lookup.TryGetValue($"z{index}", out var zText) && zText.Length > 0)
            {
                if (!double.TryParse(zText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) || !double.IsFinite(parsed))
                    throw new ArgumentException($"Level {index} Z must be a finite number.");
                z = parsed;
            }

            levels.Add(new LevelSpec(index, title, set, string.IsNullOrWhiteSpace(label) ? null : label, z));
        }

        var pair = false;
        if (lookup.TryGetValue("pair", out var pairText) && pairText.Length > 0)
            pair = ParsePair(pairText);

        var confidence = 0.95;
        if (lookup.TryGetValue("conf", out var confText) && confText.Length > 0)
        {
            if (!double.TryParse(confText, NumberStyles.Float, CultureInfo.InvariantCulture, out confidence))
                throw new ArgumentException("Confidence level must be between 0 and 1.");
        }

        if (!double.IsFinite(confidence) || confidence <= 0 || confidence >= 1)
            throw new ArgumentException("Confidence level must be between 0 and 1.");

        return new Request(levels, pair, confidence);
    }

    public static string Build(GoldMiner miner, Request request)
    {
        ArgumentNullException.ThrowIfNull(miner);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Levels.Count < 2)
            throw new ArgumentException("Stacked regression needs at least two levels (title1, set1, title2, set2).");

        var inputs = new List<StackedLevelInput>(request.Levels.Count);
        string? sharedX = null;
        string? sharedY = null;
        var xAgree = true;
        var yAgree = true;

        foreach (var level in request.Levels)
        {
            ScatterResult series;
            try
            {
                // Surface the parser's own message. AuDust turns a bad title into a null dust.
                _ = new CreateSelector(level.Title);
                series = ScatterSeries.Build(miner, level.Title, level.Set, request.Confidence);
            }
            catch (ArgumentException ex)
            {
                throw new ArgumentException($"Level {level.Index}: {ex.Message}", ex);
            }
            catch (SyntaxErrorException ex)
            {
                throw new ArgumentException($"Level {level.Index}: {ex.Message}", ex);
            }

            if (sharedX is null)
                sharedX = series.XLabel;
            else if (!string.Equals(sharedX, series.XLabel, StringComparison.Ordinal))
                xAgree = false;

            if (sharedY is null)
                sharedY = series.YLabel;
            else if (!string.Equals(sharedY, series.YLabel, StringComparison.Ordinal))
                yAgree = false;

            var z = level.Z ?? level.Index;
            var label = level.Label ?? level.Title;
            if (request.Pair)
            {
                var identified = series.Points.Select(point => (point.Id, point.X, point.Y)).ToList();
                inputs.Add(StackedLevelInput.WithIds(z, label, identified));
            }
            else
            {
                var points = series.Points.Select(point => (point.X, point.Y)).ToList();
                inputs.Add(new StackedLevelInput(z, label, points));
            }
        }

        var axes = new StackedAxes(
            XLabel: xAgree ? sharedX : null,
            YLabel: yAgree ? sharedY : null,
            ZLabel: "level");

        var curve = FitCurveMap.ToCurveFit(SharedFit(request));
        var result = curve == CurveFit.Linear
            ? StackedRegression.Fit(inputs, request.Confidence, axes: axes)
            : StackedRegression.Fit(
                inputs,
                request.Confidence,
                axes: axes,
                curve: curve,
                outOfDomain: OutOfDomainPoints.Drop);
        return LeafMembership.AnnotatePoints(result.ToJson(), LeafMembership.ById(miner.Elements));
    }

    public static string FromQuery(GoldMiner miner, IReadOnlyDictionary<string, string?> query) =>
        Build(miner, Parse(query));

    private static FitModel SharedFit(Request request)
    {
        FitModel? shared = null;
        foreach (var level in request.Levels)
        {
            var fit = TitleLanguage.Parse(level.Title).Fit;
            if (shared is null)
                shared = fit;
            else if (shared != fit)
                throw new ArgumentException(
                    $"Every level must use the same fit model. Level {level.Index} is {FitModifiers.ModelName(fit)}, not {FitModifiers.ModelName(shared.Value)}.");
        }

        return shared ?? FitModel.Linear;
    }

    private static bool TryLevelIndex(string key, out int index)
    {
        index = 0;
        string[] prefixes = ["title", "set", "label", "z"];
        foreach (var prefix in prefixes)
        {
            if (key.Length <= prefix.Length || !key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            var tail = key[prefix.Length..];
            if (tail.Length == 0 || !tail.All(char.IsDigit))
                continue;
            if (int.TryParse(tail, NumberStyles.None, CultureInfo.InvariantCulture, out index))
                return true;
        }

        return false;
    }

    private static bool ParsePair(string text)
    {
        if (text.Equals("true", StringComparison.OrdinalIgnoreCase)
            || text.Equals("1", StringComparison.Ordinal)
            || text.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || text.Equals("on", StringComparison.OrdinalIgnoreCase))
            return true;
        if (text.Equals("false", StringComparison.OrdinalIgnoreCase)
            || text.Equals("0", StringComparison.Ordinal)
            || text.Equals("no", StringComparison.OrdinalIgnoreCase)
            || text.Equals("off", StringComparison.OrdinalIgnoreCase))
            return false;
        throw new ArgumentException("pair must be true or false.");
    }
}
