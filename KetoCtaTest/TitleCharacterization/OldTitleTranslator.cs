using System.Text.RegularExpressions;
using DataMiner.TitleGrammar;
using Keto_Cta;

namespace KetoCtaTest.TitleCharacterization;

/// <summary>
/// One-time translation of a legacy title into the explicit grammar, following
/// design note 2.9. Not shipped as runtime support for old titles.
/// </summary>
internal static class OldTitleTranslator
{
    private static readonly Regex VsSplit = new(@"\s+vs\.?\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static Translation Translate(string title)
    {
        var parts = VsSplit.Split(title.Trim());
        if (parts.Length != 2)
            return Translation.Fail(title, "title is not dep vs reg");

        if (!TryTranslateSide(parts[0], out var dependent, out var depReason))
            return Translation.Fail(title, depReason);
        if (!TryTranslateSide(parts[1], out var regressor, out var regReason))
            return Translation.Fail(title, regReason);

        var translated = dependent + " vs. " + regressor;
        return new Translation(title, translated, Rejected: false, Reason: "", Kind: Classify(title, translated));
    }

    private static DifferenceKind Classify(string oldTitle, string translated)
    {
        if (ContainsMaxMin(oldTitle))
            return DifferenceKind.BuggyMaxMin;
        if (oldTitle.Contains("Ln(cac0)", StringComparison.Ordinal))
            return DifferenceKind.LowercaseLnFixed;
        if (oldTitle.Contains("LnTdQAngio0", StringComparison.OrdinalIgnoreCase) ||
            oldTitle.Contains("LnTdQangio0", StringComparison.OrdinalIgnoreCase))
            return DifferenceKind.SubjectNameWithVisitDigit;
        if (HasBareVisitName(oldTitle) || HasSubjectNameWithDigit(oldTitle) || HasOutOfRangeVisit(oldTitle))
            return DifferenceKind.LegacySilentJunk;
        if (oldTitle.Contains("Ln(Cac1+1)", StringComparison.OrdinalIgnoreCase))
            return DifferenceKind.RejectedPlusInsideLn;
        return DifferenceKind.SameNumbers;
    }

    private static bool TryTranslateSide(string side, out string translated, out string reason)
    {
        translated = "";
        reason = "";
        side = side.Trim();
        if (side.Equals("RankA", StringComparison.OrdinalIgnoreCase))
        {
            translated = "RankA";
            return true;
        }

        if (side.Equals("RankD", StringComparison.OrdinalIgnoreCase))
        {
            translated = "RankD";
            return true;
        }

        var ln = Regex.Match(side, @"^Ln\((.+)\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (ln.Success)
        {
            var inner = ln.Groups[1].Value.Trim();
            if (inner.Contains('+'))
            {
                reason = "Ln(item+1) is rejected";
                return false;
            }

            if (!TryTranslateExpr(inner, out var innerTranslated, out reason))
                return false;
            translated = "Ln(" + innerTranslated + ")";
            return true;
        }

        return TryTranslateExpr(side, out translated, out reason);
    }

    private static bool TryTranslateExpr(string expr, out string translated, out string reason)
    {
        translated = "";
        reason = "";
        expr = expr.Trim();
        var slash = expr.IndexOf('/');
        if (slash >= 0)
        {
            var left = expr[..slash];
            var right = expr[(slash + 1)..];
            if (!TryTranslateNameOrLnName(left, out var leftT, out reason))
                return false;
            if (!TryTranslateNameOrLnName(right, out var rightT, out reason))
                return false;
            translated = ParenthesizeIfNeeded(leftT) + "/" + ParenthesizeIfNeeded(rightT);
            return true;
        }

        return TryTranslateNameOrLnName(expr, out translated, out reason);
    }

    private static bool TryTranslateNameOrLnName(string name, out string translated, out string reason)
    {
        name = name.Trim();
        var ln = Regex.Match(name, @"^Ln\((.+)\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (ln.Success)
            return TryTranslateSide(name, out translated, out reason);
        return TryTranslateName(name, out translated, out reason);
    }

    private static bool TryTranslateName(string name, out string translated, out string reason)
    {
        translated = "";
        reason = "";
        var context = TitleContext.CurrentStudy;

        if (TitleLanguage.TryParse(name + " vs. Cac0", out _, out _, context) &&
            !name.Contains(' '))
        {
            // A new-syntax atom such as Cac0 or Ln(Cac0) already parses as a side.
        }

        if (IsRank(name))
        {
            translated = CanonicalRank(name);
            return true;
        }

        if (TryTranslateVisitOrDerived(name, context, out translated))
            return true;

        reason = $"cannot translate legacy name '{name}'";
        return false;
    }

    private static bool TryTranslateVisitOrDerived(string name, TitleContext context, out string translated)
    {
        translated = "";
        OldShorthandAccess.Strip(name, out var stem, out var index);

        if (index is not null)
        {
            if (TryCanonicalVariable(context, stem, out var canonical) && index < context.VisitCount)
            {
                translated = canonical + index.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }

            if (stem.StartsWith("Ln", StringComparison.OrdinalIgnoreCase) &&
                TryCanonicalVariable(context, stem[2..], out var lnCanonical) &&
                index < context.VisitCount)
            {
                translated = "Ln(" + lnCanonical + index.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
                return true;
            }

            return false;
        }

        if (TryCanonicalVariable(context, name, out _))
            return false;

        var hint = HintDerived(name, context);
        if (hint is null)
            return false;
        translated = hint;
        return true;
    }

    private static string? HintDerived(string name, TitleContext context)
    {
        // Reuse the parser hinter by asking it to reject the old name.
        try
        {
            TitleLanguage.Parse(name + " vs. Cac0", context);
            return name;
        }
        catch (ParseError error)
        {
            const string marker = "is old shorthand; write ";
            var at = error.Detail.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0)
                return null;
            var hint = error.Detail[(at + marker.Length)..].TrimEnd('.');
            return hint;
        }
    }

    private static bool TryCanonicalVariable(TitleContext context, string name, out string canonical)
    {
        foreach (var variable in context.VariableNames)
        {
            if (variable.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                canonical = variable;
                return true;
            }
        }

        canonical = "";
        return false;
    }

    private static string ParenthesizeIfNeeded(string expr)
    {
        if (expr.Contains(" + ", StringComparison.Ordinal) ||
            expr.Contains(" - ", StringComparison.Ordinal) ||
            expr.Contains(" * ", StringComparison.Ordinal) ||
            expr.Contains(" ^ ", StringComparison.Ordinal))
            return "(" + expr + ")";
        return expr;
    }

    private static bool IsRank(string name)
        => name.Equals("RankA", StringComparison.OrdinalIgnoreCase) ||
           name.Equals("RankD", StringComparison.OrdinalIgnoreCase);

    private static string CanonicalRank(string name)
        => name.Equals("RankA", StringComparison.OrdinalIgnoreCase) ? "RankA" : "RankD";

    private static bool ContainsMaxMin(string title)
        => Regex.IsMatch(title, @"\b(Ln)?(Max|Min)(Cac|Ncpv)", RegexOptions.IgnoreCase);

    private static bool HasBareVisitName(string title)
        => Regex.IsMatch(title, @"(^|[\s/(])(Tps|Cac|Ncpv|Tcpv|Pav|Qangio|LnTps|LnCac|LnNcpv|LnTcpv|LnPav|LnQangio)([\s/)]|$)", RegexOptions.IgnoreCase);

    private static bool HasSubjectNameWithDigit(string title)
        => Regex.IsMatch(title, @"(D|LnD|GeoMean|LnGeoMean|Td|LnTd|Max|Min|LnMax|LnMin)[A-Za-z]+\d", RegexOptions.IgnoreCase)
           || Regex.IsMatch(title, @"Predict\d", RegexOptions.IgnoreCase);

    private static bool HasOutOfRangeVisit(string title)
        => Regex.IsMatch(title, @"(Cac|Ncpv|Tps|Tcpv|Pav|Qangio)[2-9]", RegexOptions.IgnoreCase);

    internal readonly record struct Translation(
        string OldTitle,
        string NewTitle,
        bool Rejected,
        string Reason,
        DifferenceKind Kind)
    {
        public static Translation Fail(string oldTitle, string reason)
            => new(oldTitle, "", true, reason, Classify(oldTitle, ""));
    }

    internal enum DifferenceKind
    {
        SameNumbers,
        BuggyMaxMin,
        LowercaseLnFixed,
        SubjectNameWithVisitDigit,
        LegacySilentJunk,
        RejectedPlusInsideLn
    }
}

internal static class OldShorthandAccess
{
    public static void Strip(string identifier, out string name, out int? index)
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
