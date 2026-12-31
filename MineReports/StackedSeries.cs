using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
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

    public sealed record Request(IReadOnlyList<LevelSpec> Levels, bool Pair, double Confidence, bool LogAxes = false, bool CompactTicks = false);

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

        lookup.TryGetValue("axes", out var axes);
        lookup.TryGetValue("compactTicks", out var compactTicks);
        return new Request(levels, pair, confidence, LogView.Requested(axes), LogView.CompactTicks(compactTicks));
    }

    public static string Build(GoldMiner miner, Request request, IReadOnlyList<Dust>? session = null)
    {
        ArgumentNullException.ThrowIfNull(miner);
        ArgumentNullException.ThrowIfNull(request);
        session ??= [];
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
            // Keep subject ids on every level so each point can carry its leaf set.
            // Pairing (displacements) still follows request.Pair.
            var identified = series.Points.Select(point => (point.Id, point.X, point.Y)).ToList();
            inputs.Add(StackedLevelInput.WithIds(z, label, identified));
        }

        var axes = new StackedAxes(
            XLabel: xAgree ? sharedX : null,
            YLabel: yAgree ? sharedY : null,
            ZLabel: "level");

        var fit = SharedFit(request);
        var result = fit.HasOffset
            ? StackedRegression.Fit(
                inputs,
                FitLibrary.Transform(fit),
                request.Confidence,
                axes: axes,
                outOfDomain: OutOfDomainPoints.Drop)
            : FitLibrary.StandardCurve(fit.Model) == CurveFit.Linear
                ? StackedRegression.Fit(inputs, request.Confidence, axes: axes)
                : StackedRegression.Fit(
                    inputs,
                    request.Confidence,
                    axes: axes,
                    curve: FitLibrary.StandardCurve(fit.Model),
                    outOfDomain: OutOfDomainPoints.Drop);
        var json = AddDecorations(result.ToJson(), request, result, miner, session);
        if (!request.Pair)
            json = ClearPairing(json);
        json = LeafMembership.AnnotatePoints(json, LeafMembership.ById(miner.Elements));
        if (!request.LogAxes)
            return json;
        return LogView.Attach(json, LogView.ForStacked(result, request.Levels, request.Confidence, request.Pair, request.CompactTicks));
    }

    /// <summary>
    /// Drop displacement pairing from stacked JSON while leaving point ids in place.
    /// Numbers are copied raw so the rest of the document stays as <c>ToJson</c> wrote it.
    /// </summary>
    private static string ClearPairing(string json)
    {
        using var document = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                writer.WritePropertyName(property.Name);
                if (property.NameEquals("displacements") || property.NameEquals("unpairedCounts"))
                {
                    writer.WriteStartArray();
                    writer.WriteEndArray();
                }
                else
                {
                    WriteRaw(property.Value, writer);
                }
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteRaw(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    WriteRaw(property.Value, writer);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteRaw(item, writer);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText());
                break;
            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;
            case JsonValueKind.Null:
                writer.WriteNullValue();
                break;
            default:
                writer.WriteRawValue(element.GetRawText());
                break;
        }
    }

    public static string FromQuery(GoldMiner miner, IReadOnlyDictionary<string, string?> query, IReadOnlyList<Dust>? session = null) =>
        Build(miner, Parse(query), session);

    private static FitSpec SharedFit(Request request)
    {
        FitSpec? shared = null;
        foreach (var level in request.Levels)
        {
            var fit = TitleLanguage.Parse(level.Title).Fit;
            if (shared is null)
                shared = fit;
            else if (shared != fit)
                throw new ArgumentException(
                    $"Every level must use the same fit model. Level {level.Index} is {FitModifiers.Describe(fit)}, not {FitModifiers.Describe(shared)}.");
        }

        return shared ?? FitSpec.Linear;
    }

    /// <summary>
    /// Adds the C# decoration to each stacked level so the page can show it
    /// without computing a transform.
    /// </summary>
    private static string AddDecorations(
        string json,
        Request request,
        StackedRegressionResult result,
        GoldMiner miner,
        IReadOnlyList<Dust> session)
    {
        using var document = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                writer.WritePropertyName(property.Name);
                if (property.NameEquals("levels") && property.Value.ValueKind == JsonValueKind.Array)
                {
                    writer.WriteStartArray();
                    var index = 0;
                    foreach (var level in property.Value.EnumerateArray())
                    {
                        writer.WriteStartObject();
                        foreach (var field in level.EnumerateObject())
                        {
                            writer.WritePropertyName(field.Name);
                            WriteRaw(field.Value, writer);
                        }

                        writer.WriteString("decoration", DecorationForLevel(level, request, index));
                        WriteLevelLikelihood(writer, result, index);
                        writer.WriteEndObject();
                        index++;
                    }

                    writer.WriteEndArray();
                }
                else
                {
                    WriteRaw(property.Value, writer);
                }
            }

            WriteJointAndStereo(writer, request, result, miner, session);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteLevelLikelihood(Utf8JsonWriter writer, StackedRegressionResult result, int index)
    {
        if (index < 0 || index >= result.Levels.Count)
            return;
        var level = result.Levels[index];
        WriteStat(writer, "logLikelihood", level.LogLikelihood);
        WriteStat(writer, "aicc", level.Aicc);
        WriteStat(writer, "bic", level.Bic);
    }

    private static void WriteJointAndStereo(
        Utf8JsonWriter writer,
        Request request,
        StackedRegressionResult result,
        GoldMiner miner,
        IReadOnlyList<Dust> session)
    {
        var dependents = request.Levels
            .Select(level => TitleLanguage.TryParse(level.Title, out var parsed, out _) ? parsed!.CanonicalDependent : level.Title)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var sameDependent = dependents.Length == 1;
        var extra = JointExtraParameters(request, session);
        var overlap = LevelsOverlap(miner, request);
        writer.WriteBoolean("sameDependent", sameDependent);
        writer.WriteBoolean("levelsOverlap", overlap);
        if (sameDependent)
        {
            writer.WritePropertyName("jointFit");
            writer.WriteStartObject();
            WriteStat(writer, "logLikelihood", result.LogLikelihood);
            WriteStat(writer, "aicc", result.Aicc(extra));
            WriteStat(writer, "bic", result.Bic(extra));
            writer.WriteNumber("extraParameters", extra);
            writer.WriteNumber("k", 3 * request.Levels.Count + extra);
            var mark = JointMark(request, session, extra);
            if (mark is null)
                writer.WriteNull("kMark");
            else
                writer.WriteString("kMark", mark);
            if (overlap)
                writer.WriteString("independenceNote", "The library treats the levels as independent.");
            else
                writer.WriteNull("independenceNote");
            writer.WriteEndObject();
        }
        else
        {
            writer.WriteNull("jointFit");
        }

        if (request.Levels.Count == 2)
        {
            var first = miner.AuDust(ParseSet(request.Levels[0].Set), request.Levels[0].Title);
            var second = miner.AuDust(ParseSet(request.Levels[1].Set), request.Levels[1].Title);
            writer.WritePropertyName("stereoComparison");
            writer.WriteStartObject();
            if (first is null || second is null)
            {
                writer.WriteBoolean("comparable", false);
                WriteStat(writer, "deltaAicc", double.NaN);
                writer.WriteString("text", "not comparable");
            }
            else
            {
                var extraFirst = FitComparison.ExtraParameters(session, request.Levels[0].Title, request.Levels[0].Set);
                var extraSecond = FitComparison.ExtraParameters(session, request.Levels[1].Title, request.Levels[1].Set);
                var compared = FitComparison.CompareStereo(first, second, extraFirst, extraSecond);
                writer.WriteBoolean("comparable", compared.Comparable);
                WriteStat(writer, "deltaAicc", compared.DeltaAicc);
                if (compared.Comparable)
                    writer.WriteNull("text");
                else
                    writer.WriteString("text", compared.Message ?? "not comparable");
                WriteStat(writer, "logLikelihoodA", first.Regression.LogLikelihood);
                WriteStat(writer, "aiccA", first.Regression.Aicc(extraFirst));
                WriteStat(writer, "bicA", first.Regression.Bic(extraFirst));
                WriteStat(writer, "logLikelihoodB", second.Regression.LogLikelihood);
                WriteStat(writer, "aiccB", second.Regression.Aicc(extraSecond));
                WriteStat(writer, "bicB", second.Regression.Bic(extraSecond));
                writer.WriteNumber("extraParametersA", extraFirst);
                writer.WriteNumber("extraParametersB", extraSecond);
                var markA = FitComparison.Tuning(session).Mark(request.Levels[0].Title);
                var markB = FitComparison.Tuning(session).Mark(request.Levels[1].Title);
                if (!session.Any(dust => SameTitleSet(dust, request.Levels[0].Title, request.Levels[0].Set)))
                    markA = null;
                if (!session.Any(dust => SameTitleSet(dust, request.Levels[1].Title, request.Levels[1].Set)))
                    markB = null;
                if (markA is null) writer.WriteNull("kMarkA"); else writer.WriteString("kMarkA", markA);
                if (markB is null) writer.WriteNull("kMarkB"); else writer.WriteString("kMarkB", markB);
            }

            writer.WriteEndObject();
        }
    }

    private static int JointExtraParameters(Request request, IReadOnlyList<Dust> session)
    {
        var extra = 0;
        foreach (var level in request.Levels)
            extra = Math.Max(extra, FitComparison.ExtraParameters(session, level.Title, level.Set));
        return extra;
    }

    private static string? JointMark(Request request, IReadOnlyList<Dust> session, int extra)
    {
        if (extra <= 0)
            return null;
        foreach (var level in request.Levels)
        {
            if (FitComparison.ExtraParameters(session, level.Title, level.Set) != extra)
                continue;
            var mark = FitComparison.Tuning(session).Mark(level.Title, request.Levels.Count);
            if (mark is not null)
                return mark;
        }

        return null;
    }

    private static bool LevelsOverlap(GoldMiner miner, Request request)
    {
        HashSet<string>? seen = null;
        foreach (var level in request.Levels)
        {
            var dust = miner.AuDust(ParseSet(level.Set), level.Title);
            if (dust is null)
                continue;
            var ids = dust.Regression.IdPoints.ToHashSet(StringComparer.Ordinal);
            if (seen is null)
            {
                seen = ids;
                continue;
            }

            if (ids.Overlaps(seen))
                return true;
            seen.UnionWith(ids);
        }

        return false;
    }

    private static bool SameTitleSet(Dust dust, string title, string set)
    {
        if (!dust.SetName.ToString().Equals(set, StringComparison.OrdinalIgnoreCase))
            return false;
        return TitleLanguage.TryParse(dust.RegressionName, out var left, out _) &&
               TitleLanguage.TryParse(title, out var right, out _) &&
               left is not null && right is not null &&
               left.CanonicalTitle == right.CanonicalTitle;
    }

    private static SetName ParseSet(string setName)
        => Enum.Parse<SetName>(setName.Trim(), ignoreCase: true);

    private static void WriteStat(Utf8JsonWriter writer, string name, double value)
    {
        if (double.IsFinite(value))
            writer.WriteNumber(name, value);
        else if (double.IsNaN(value))
            writer.WriteString(name, "NaN");
        else
            writer.WriteString(name, double.IsPositiveInfinity(value) ? "Infinity" : "-Infinity");
    }

    private static string DecorationForLevel(JsonElement level, Request request, int index)
    {
        LevelSpec? spec = null;
        if (level.TryGetProperty("z", out var zElement) && zElement.TryGetDouble(out var z))
            spec = request.Levels.FirstOrDefault(item => (item.Z ?? item.Index) == z);
        spec ??= index < request.Levels.Count ? request.Levels[index] : null;
        if (spec is not null && TitleLanguage.TryParse(spec.Title, out var parsed, out _) && parsed is not null)
            return FitModifiers.Decoration(parsed.Fit);
        return FitModifiers.Decoration(FitSpec.Linear);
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
