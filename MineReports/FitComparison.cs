using DataMiner;
using DataMiner.TitleGrammar;
using LinearRegression;

namespace MineReports;

/// <summary>
/// Session-scoped comparison groups, tuned-offset <c>k</c>, ΔAICc and BH q.
/// Every statistic is read from <see cref="LinearRegression"/>; this type only
/// groups rows, chooses extraParameters, and calls the library.
/// </summary>
public static class FitComparison
{
    public static IReadOnlyList<ComparedFit> Annotate(IReadOnlyList<Dust> session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var parsed = new ParsedTitle?[session.Count];
        for (var i = 0; i < session.Count; i++)
            parsed[i] = TryParse(session[i].RegressionName);

        var tuning = TuningTable.From(session, parsed);
        var extras = new int[session.Count];
        var marks = new string?[session.Count];
        for (var i = 0; i < session.Count; i++)
        {
            extras[i] = parsed[i] is { } title ? tuning.ExtraParameters(title) : 0;
            marks[i] = parsed[i] is { } marked ? tuning.Mark(marked, stackedLevels: 1) : null;
        }

        var qByKey = BenjaminiHochbergByKey(session);
        var groups = FormGroups(session, parsed, extras);
        var rows = new ComparedFit[session.Count];
        for (var i = 0; i < session.Count; i++)
        {
            var dust = session[i];
            var title = parsed[i];
            var extra = extras[i];
            var regression = dust.Regression;
            var group = groups.ByIndex[i];
            rows[i] = new ComparedFit(
                dust,
                title?.CanonicalDependent ?? dust.RegressionName,
                title?.CanonicalRegressor ?? "",
                title?.BaseTitleId ?? "",
                extra,
                3 + extra,
                marks[i],
                regression.LogLikelihood,
                regression.Aicc(extra),
                regression.Bic(extra),
                group.DeltaAicc,
                group.Letter,
                group.Tooltip,
                group.Id,
                qByKey.Q.TryGetValue(dust.Key, out var q) ? q : double.NaN,
                qByKey.ValidCount,
                i);
        }

        return rows;
    }

    public static SessionTuning Tuning(IReadOnlyList<Dust> session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var parsed = session.Select(dust => TryParse(dust.RegressionName)).ToArray();
        return new SessionTuning(TuningTable.From(session, parsed), session);
    }

    public static int ExtraParameters(IReadOnlyList<Dust> session, string title, string set)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!TitleLanguage.TryParse(title, out var parsed, out _) || parsed is null)
            return 0;

        var inSession = session.Any(dust =>
            dust.SetName.ToString().Equals(set, StringComparison.OrdinalIgnoreCase) &&
            TitleLanguage.TryParse(dust.RegressionName, out var other, out _) &&
            other is not null &&
            other.CanonicalTitle == parsed.CanonicalTitle);
        if (!inSession)
            return 0;

        return Tuning(session).ExtraParameters(parsed);
    }

    public static string? Mark(bool xTuned, bool yTuned, int extraParameters, int stackedLevels)
    {
        if (extraParameters <= 0)
            return null;

        var k = 3 * stackedLevels + extraParameters;
        if (xTuned && yTuned)
            return $"k = {k}: x and y offsets tuned";
        if (xTuned)
            return $"k = {k}: x offset tuned";
        if (yTuned)
            return $"k = {k}: y offset tuned";
        return null;
    }

    public static bool Comparable(Dust left, Dust right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (left.SetName != right.SetName)
            return false;
        if (!TitleLanguage.TryParse(left.RegressionName, out var a, out _) || a is null)
            return false;
        if (!TitleLanguage.TryParse(right.RegressionName, out var b, out _) || b is null)
            return false;
        if (!string.Equals(a.BaseTitleId, b.BaseTitleId, StringComparison.Ordinal))
            return false;
        return SameSubjects(left.Regression, right.Regression);
    }

    public static StereoComparison CompareStereo(Dust first, Dust second, int extraFirst, int extraSecond)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (!Comparable(first, second))
            return new StereoComparison(false, double.NaN, "not comparable");

        var delta = FitLikelihood.DeltaAicc(second.Regression, first.Regression, extraSecond, extraFirst);
        if (double.IsNaN(delta))
            return new StereoComparison(false, double.NaN, "not comparable");
        return new StereoComparison(true, delta, null);
    }

    public static IReadOnlyList<ComparedFit> Sort(IReadOnlyList<ComparedFit> rows, string key, bool ascending)
    {
        ArgumentNullException.ThrowIfNull(rows);
        key ??= "";
        if (key is "aicc" or "deltaAicc" or "bic")
            return SortByGroup(rows, key, ascending);

        return rows
            .Select((row, index) => (row, index))
            .OrderBy(item => UndefinedRank(ValueOf(item.row, key)))
            .ThenBy(item => SortValue(item.row, key), ascending ? Comparer<double>.Default : Reverse.Instance)
            .ThenBy(item => item.index)
            .Select(item => item.row)
            .ToList();
    }

    public static bool SameSubjects(RegressionPvalue left, RegressionPvalue right)
    {
        var a = left.IdPoints.ToArray();
        var b = right.IdPoints.ToArray();
        if (a.Length != b.Length)
            return false;
        var leftIds = new HashSet<string>(a, StringComparer.Ordinal);
        return b.All(leftIds.Contains) && leftIds.Count == new HashSet<string>(b, StringComparer.Ordinal).Count;
    }

    private static IReadOnlyList<ComparedFit> SortByGroup(IReadOnlyList<ComparedFit> rows, string key, bool ascending)
    {
        return rows
            .Select((row, index) => (row, index))
            .OrderBy(item => item.row.Dependent, StringComparer.Ordinal)
            .ThenBy(item => item.row.Regressor, StringComparer.Ordinal)
            .ThenBy(item => item.row.Dust.SetName.ToString(), StringComparer.Ordinal)
            .ThenBy(item => item.row.GroupId, StringComparer.Ordinal)
            .ThenBy(item => UndefinedRank(ValueOf(item.row, key)))
            .ThenBy(item => SortValue(item.row, key), ascending ? Comparer<double>.Default : Reverse.Instance)
            .ThenBy(item => item.index)
            .Select(item => item.row)
            .ToList();
    }

    private static double ValueOf(ComparedFit row, string key) => key switch
    {
        "aicc" => row.Aicc,
        "deltaAicc" => row.DeltaAicc,
        "bic" => row.Bic,
        "q" => row.Q,
        "n" => row.Dust.N,
        "slope" => row.Dust.Slope,
        "rSquared" => row.Dust.RSquared,
        "p" => row.Dust.PValue,
        "negLog10" => row.Dust.PValue is > 0 and <= 1 ? -Math.Log10(row.Dust.PValue) : double.NaN,
        _ => double.NaN
    };

    private static int UndefinedRank(double value) => double.IsNaN(value) ? 1 : 0;

    private static double SortValue(double value) => double.IsNaN(value) ? 0 : value;

    private static double SortValue(ComparedFit row, string key) => SortValue(ValueOf(row, key));

    private static ParsedTitle? TryParse(string title)
        => TitleLanguage.TryParse(title, out var parsed, out _) ? parsed : null;

    private static QFamily BenjaminiHochbergByKey(IReadOnlyList<Dust> session)
    {
        var keys = new List<Guid>();
        var pValues = new List<double>();
        var seen = new HashSet<Guid>();
        foreach (var dust in session)
        {
            if (!seen.Add(dust.Key))
                continue;
            keys.Add(dust.Key);
            pValues.Add(dust.PValue);
        }

        var qValues = RegressionQValue.BenjaminiHochberg(pValues);
        var map = new Dictionary<Guid, double>();
        for (var i = 0; i < keys.Count; i++)
            map[keys[i]] = qValues[i];
        var valid = pValues.Count(p => double.IsFinite(p) && p >= 0 && p <= 1);
        return new QFamily(map, valid);
    }

    private static GroupIndex FormGroups(IReadOnlyList<Dust> session, ParsedTitle?[] parsed, int[] extras)
    {
        var buckets = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var i = 0; i < session.Count; i++)
        {
            var key = GroupKey(session[i], parsed[i]);
            if (!buckets.TryGetValue(key, out var list))
            {
                list = [];
                buckets[key] = list;
            }

            list.Add(i);
        }

        var familyCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var pair in buckets)
        {
            var family = FamilyKey(session[pair.Value[0]], parsed[pair.Value[0]]);
            familyCounts[family] = familyCounts.GetValueOrDefault(family) + 1;
        }

        var letterByGroup = AssignLetters(session, parsed, buckets);
        var byIndex = new GroupInfo[session.Count];
        foreach (var (key, members) in buckets)
        {
            var reference = ReferenceIndex(session, members, extras);
            var letter = familyCounts[FamilyKey(session[members[0]], parsed[members[0]])] > 1
                ? letterByGroup[key]
                : null;
            var referenceTitle = session[reference].RegressionName;
            var n = (int)session[reference].N;
            var tooltip = members.Count == 1
                ? "No other comparable fit."
                : $"Reference {referenceTitle}, N = {n}.";
            if (letter is not null)
                tooltip += $" Group {letter}.";

            foreach (var index in members)
            {
                double delta;
                if (index == reference)
                    delta = 0;
                else
                    delta = FitLikelihood.DeltaAicc(
                        session[index].Regression,
                        session[reference].Regression,
                        extras[index],
                        extras[reference]);

                byIndex[index] = new GroupInfo(key, delta, letter, tooltip);
            }
        }

        return new GroupIndex(byIndex);
    }

    private static Dictionary<string, string> AssignLetters(
        IReadOnlyList<Dust> session,
        ParsedTitle?[] parsed,
        Dictionary<string, List<int>> buckets)
    {
        var byFamily = new Dictionary<string, List<(string Key, int N, int First)>>(StringComparer.Ordinal);
        foreach (var (key, members) in buckets)
        {
            var family = FamilyKey(session[members[0]], parsed[members[0]]);
            if (!byFamily.TryGetValue(family, out var list))
            {
                list = [];
                byFamily[family] = list;
            }

            list.Add((key, (int)session[members[0]].N, members[0]));
        }

        var letters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var family in byFamily.Values)
        {
            var ordered = family
                .OrderByDescending(item => item.N)
                .ThenBy(item => item.First)
                .ToList();
            for (var i = 0; i < ordered.Count; i++)
                letters[ordered[i].Key] = LetterAt(i);
        }

        return letters;
    }

    private static string LetterAt(int index)
    {
        var n = index;
        var text = "";
        do
        {
            text = (char)('A' + n % 26) + text;
            n = n / 26 - 1;
        } while (n >= 0);
        return text;
    }

    private static int ReferenceIndex(IReadOnlyList<Dust> session, List<int> members, int[] extras)
    {
        int? best = null;
        var bestAicc = double.PositiveInfinity;
        foreach (var index in members)
        {
            var aicc = session[index].Regression.Aicc(extras[index]);
            if (double.IsNaN(aicc))
                continue;
            if (best is null || aicc < bestAicc)
            {
                best = index;
                bestAicc = aicc;
            }
        }

        return best ?? members[0];
    }

    private static string GroupKey(Dust dust, ParsedTitle? title)
    {
        var ids = dust.Regression.IdPoints.OrderBy(id => id, StringComparer.Ordinal);
        return $"{title?.BaseTitleId ?? dust.RegressionName}\n{dust.SetName}\n{string.Join(",", ids)}";
    }

    private static string FamilyKey(Dust dust, ParsedTitle? title)
        => $"{title?.BaseTitleId ?? dust.RegressionName}\n{dust.SetName}";

    private sealed class Reverse : IComparer<double>
    {
        public static Reverse Instance { get; } = new();
        public int Compare(double x, double y) => y.CompareTo(x);
    }

    private sealed record GroupInfo(string Id, double DeltaAicc, string? Letter, string Tooltip);

    private sealed record GroupIndex(GroupInfo[] ByIndex);

    private sealed record QFamily(Dictionary<Guid, double> Q, int ValidCount);

    internal sealed class TuningTable
    {
        private readonly Dictionary<string, AxisOffsets> _byPairModel = new(StringComparer.Ordinal);

        public static TuningTable From(IReadOnlyList<Dust> session, ParsedTitle?[] parsed)
        {
            var table = new TuningTable();
            for (var i = 0; i < session.Count; i++)
            {
                if (parsed[i] is not { } title)
                    continue;
                var key = title.BaseTitleId + "\n" + title.Fit.Model;
                if (!table._byPairModel.TryGetValue(key, out var axes))
                {
                    axes = new AxisOffsets();
                    table._byPairModel[key] = axes;
                }

                if (title.Fit.OffsetX is double ax)
                    axes.X.Add(ax);
                if (title.Fit.OffsetY is double ay)
                    axes.Y.Add(ay);
            }

            return table;
        }

        public int ExtraParameters(ParsedTitle title)
        {
            TunedAxes(title, out var x, out var y);
            return (x ? 1 : 0) + (y ? 1 : 0);
        }

        public string? Mark(ParsedTitle title, int stackedLevels)
        {
            TunedAxes(title, out var x, out var y);
            return FitComparison.Mark(x, y, (x ? 1 : 0) + (y ? 1 : 0), stackedLevels);
        }

        public void TunedAxes(ParsedTitle title, out bool xTuned, out bool yTuned)
        {
            xTuned = false;
            yTuned = false;
            if (!title.Fit.HasOffset)
                return;
            if (!_byPairModel.TryGetValue(title.BaseTitleId + "\n" + title.Fit.Model, out var axes))
                return;
            xTuned = title.Fit.OffsetX is not null && axes.X.Count >= 2;
            yTuned = title.Fit.OffsetY is not null && axes.Y.Count >= 2;
        }

        private sealed class AxisOffsets
        {
            public HashSet<double> X { get; } = [];
            public HashSet<double> Y { get; } = [];
        }
    }
}

public sealed class SessionTuning
{
    private readonly FitComparison.TuningTable _table;
    private readonly IReadOnlyList<Dust> _session;

    internal SessionTuning(FitComparison.TuningTable table, IReadOnlyList<Dust> session)
    {
        _table = table;
        _session = session;
    }

    public IReadOnlyList<Dust> Session => _session;

    public int ExtraParameters(ParsedTitle title) => _table.ExtraParameters(title);

    public int ExtraParameters(string title)
        => TitleLanguage.TryParse(title, out var parsed, out _) && parsed is not null
            ? ExtraParameters(parsed)
            : 0;

    public string? Mark(string title, int stackedLevels = 1)
        => TitleLanguage.TryParse(title, out var parsed, out _) && parsed is not null
            ? _table.Mark(parsed, stackedLevels)
            : null;
}

public sealed record ComparedFit(
    Dust Dust,
    string Dependent,
    string Regressor,
    string BaseTitleId,
    int ExtraParameters,
    int K,
    string? KMark,
    double LogLikelihood,
    double Aicc,
    double Bic,
    double DeltaAicc,
    string? GroupLetter,
    string DeltaTooltip,
    string GroupId,
    double Q,
    int QValidCount,
    int MineIndex);

public sealed record StereoComparison(bool Comparable, double DeltaAicc, string? Message);
