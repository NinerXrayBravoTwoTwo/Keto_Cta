using System.Text.RegularExpressions;

namespace DataMiner.TitleGrammar;

/// <summary>
/// Hints for the old prefix shorthand. The new grammar does not parse these names.
/// </summary>
internal static class OldShorthand
{
    private static readonly Regex LnPrefixed = new(
        @"^Ln(?<rest>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string? Hint(string identifier, TitleContext context)
    {
        if (string.IsNullOrEmpty(identifier))
            return null;

        if (TryHintCore(identifier, context, out var hint))
            return hint;

        var ln = LnPrefixed.Match(identifier);
        if (ln.Success && TryHintCore(ln.Groups["rest"].Value, context, out var inner))
            return $"Ln({inner})";

        if (ln.Success)
        {
            var rest = ln.Groups["rest"].Value;
            if (TryVisitVariable(rest, context, out var canonical))
                return $"Ln({canonical})";
        }

        return null;
    }

    private static bool TryHintCore(string identifier, TitleContext context, out string hint)
    {
        hint = "";
        if (TryPrefixedMeasure(identifier, "GeoMean", context, out var geo))
        {
            hint = $"({geo}0 * {geo}1) ^ 0.5";
            return true;
        }

        if (TryPrefixedMeasure(identifier, "LnGeoMean", context, out var lnGeo))
        {
            hint = $"Ln(({lnGeo}0 * {lnGeo}1) ^ 0.5)";
            return true;
        }

        if (TryPrefixedMeasure(identifier, "Max", context, out var max))
        {
            hint = $"Max({max}0, {max}1)";
            return true;
        }

        if (TryPrefixedMeasure(identifier, "Min", context, out var min))
        {
            hint = $"Min({min}0, {min}1)";
            return true;
        }

        if (TryPrefixedMeasure(identifier, "Td", context, out var td))
        {
            hint = $"Td({td}0, {td}1, 1)";
            return true;
        }

        if (TryPrefixedMeasure(identifier, "LnTd", context, out var lnTd))
        {
            hint = $"Ln(Td({lnTd}0, {lnTd}1, 1))";
            return true;
        }

        if (TryPredict(identifier, context, out var predict))
        {
            hint = predict;
            return true;
        }

        if (TryDelta(identifier, context, out var delta))
        {
            hint = delta;
            return true;
        }

        return false;
    }

    private static bool TryDelta(string identifier, TitleContext context, out string hint)
    {
        hint = "";
        var ln = false;
        var body = identifier;
        if (body.StartsWith("LnD", StringComparison.OrdinalIgnoreCase))
        {
            ln = true;
            body = body[3..];
        }
        else if (body.StartsWith("D", StringComparison.OrdinalIgnoreCase) && body.Length > 1)
        {
            body = body[1..];
        }
        else
        {
            return false;
        }

        StripTrailingDigits(body, out var name, out _);
        if (!context.VariableLookup.TryGetValue(name, out var canonical))
            return false;

        var expr = $"{canonical}1 - {canonical}0";
        hint = ln ? $"Ln({expr})" : expr;
        return true;
    }

    private static bool TryPredict(string identifier, TitleContext context, out string hint)
    {
        hint = "";
        var ln = false;
        var body = identifier;
        if (body.StartsWith("Ln", StringComparison.OrdinalIgnoreCase) &&
            body.EndsWith("Predict", StringComparison.OrdinalIgnoreCase))
        {
            ln = true;
            body = body[2..];
        }

        if (!body.EndsWith("Predict", StringComparison.OrdinalIgnoreCase) || body.Length <= "Predict".Length)
            return false;

        var name = body[..^"Predict".Length];
        StripTrailingDigits(name, out name, out _);
        if (!context.VariableLookup.TryGetValue(name, out var canonical))
            return false;

        var expr = $"Predict({canonical}0, {canonical}1, 1, 1)";
        hint = ln ? $"Ln({expr})" : expr;
        return true;
    }

    private static bool TryPrefixedMeasure(string identifier, string prefix, TitleContext context, out string canonical)
    {
        canonical = "";
        if (!identifier.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || identifier.Length <= prefix.Length)
            return false;

        var rest = identifier[prefix.Length..];
        StripTrailingDigits(rest, out var name, out _);
        return context.VariableLookup.TryGetValue(name, out canonical!);
    }

    private static bool TryVisitVariable(string identifier, TitleContext context, out string canonicalVisit)
    {
        canonicalVisit = "";
        StripTrailingDigits(identifier, out var name, out var index);
        if (index is null)
            return false;
        if (!context.VariableLookup.TryGetValue(name, out var canonical))
            return false;
        canonicalVisit = canonical + index.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return true;
    }

    internal static void StripTrailingDigits(string identifier, out string name, out int? index)
    {
        var i = identifier.Length;
        while (i > 0 && char.IsDigit(identifier[i - 1]))
            i--;

        name = identifier[..i];
        if (i == identifier.Length || i == 0)
        {
            index = null;
            return;
        }

        index = int.Parse(identifier[i..], System.Globalization.CultureInfo.InvariantCulture);
    }
}
