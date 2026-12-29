using System.Globalization;

namespace DataMiner.TitleGrammar;

/// <summary>
/// Named fit modifiers on a title suffix. Only <c>fit</c> is defined:
/// linear (default), exp, power, and log, optionally with a log offset.
/// </summary>
public static class FitModifiers
{
    public static readonly string[] KnownNames = ["fit"];
    public static readonly string[] KnownFits = ["linear", "exp", "power", "log"];

    public static FitSpec Resolve(IReadOnlyList<TitleModifier> modifiers, TitleSide dependent, TitleSide regressor)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fit = FitSpec.Linear;

        foreach (var modifier in modifiers)
        {
            if (!modifier.RawName.Equals("fit", StringComparison.OrdinalIgnoreCase))
            {
                throw new ParseError(
                    $"unknown modifier '{modifier.RawName}'. Known modifiers: fit",
                    modifier.Column,
                    modifier.RawName,
                    EditDistance.Nearest(modifier.RawName, KnownNames));
            }

            if (!seen.Add("fit"))
                throw new ParseError("modifier 'fit' is given twice", modifier.Column, modifier.RawName);

            fit = ParseFit(modifier);
        }

        ValidateCombination(fit.Model, dependent, regressor);
        return fit;
    }

    public static string CanonicalSuffix(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        if (fit.Model == FitModel.Linear)
            return "";

        var suffix = " | fit=" + ModelName(fit.Model);
        if (fit.Offset is double a)
        {
            suffix += " +" + FormatOffset(a);
            if (fit.Unsigned)
                suffix += " unsigned";
        }

        return suffix;
    }

    public static string FormatOffset(double a)
        => (a == 0 ? 0.0 : a).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Display-only chart decoration. Offset decorations mirror the title grammar.
    /// </summary>
    public static string Decoration(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        var decoration = fit.Model switch
        {
            FitModel.Linear => "(x, y)",
            FitModel.Exp => "(x, ln(y)) - Exp",
            FitModel.Log => "(ln(x), y) - Log",
            FitModel.Power => "(ln(x), ln(y)) - Pwr",
            _ => throw new ArgumentOutOfRangeException(nameof(fit), fit.Model, null)
        };

        if (fit.Offset is double a)
        {
            decoration += " +" + FormatOffset(a);
            if (fit.Unsigned)
                decoration += " unsigned";
        }

        return decoration;
    }

    /// <summary>
    /// Store transform label for a standard fit. Offset fits use the library
    /// <c>CurveTransform.Name</c> instead.
    /// </summary>
    public static string TransformName(FitModel fit) => fit switch
    {
        FitModel.Linear => "(x, y)",
        FitModel.Exp => "(x, ln y)",
        FitModel.Power => "(ln x, ln y)",
        FitModel.Log => "(ln x, y)",
        _ => throw new ArgumentOutOfRangeException(nameof(fit), fit, null)
    };

    public static string ModelName(FitModel fit) => fit switch
    {
        FitModel.Linear => "linear",
        FitModel.Exp => "exp",
        FitModel.Power => "power",
        FitModel.Log => "log",
        _ => throw new ArgumentOutOfRangeException(nameof(fit), fit, null)
    };

    public static string Describe(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        var text = ModelName(fit.Model);
        if (fit.Offset is double a)
        {
            text += " +" + FormatOffset(a);
            if (fit.Unsigned)
                text += " unsigned";
        }

        return text;
    }

    private static FitSpec ParseFit(TitleModifier modifier)
    {
        var model = ParseModel(modifier);
        if (modifier.Offset is null && !modifier.Unsigned)
            return new FitSpec(model);

        if (model == FitModel.Linear)
        {
            throw new ParseError(
                "fit=linear takes no offset",
                modifier.OffsetColumn == 0 ? modifier.Column : modifier.OffsetColumn,
                modifier.RawValue);
        }

        if (modifier.Offset is not double a)
        {
            throw new ParseError(
                "unsigned needs +a, for example fit=exp +0.5 unsigned",
                modifier.Column,
                modifier.RawValue);
        }

        if (!double.IsFinite(a))
        {
            throw new ParseError(
                "a must be finite",
                modifier.OffsetColumn == 0 ? modifier.Column : modifier.OffsetColumn,
                modifier.RawValue);
        }

        if (a < 0)
        {
            throw new ParseError(
                "a must not be negative",
                modifier.OffsetColumn == 0 ? modifier.Column : modifier.OffsetColumn,
                modifier.RawValue);
        }

        if (!modifier.Unsigned && a == 0)
        {
            throw new ParseError(
                "signed offset needs a > 0; use +0 unsigned for the unsigned form",
                modifier.OffsetColumn == 0 ? modifier.Column : modifier.OffsetColumn,
                "0");
        }

        return new FitSpec(model, a, modifier.Unsigned);
    }

    private static FitModel ParseModel(TitleModifier modifier)
    {
        if (modifier.RawValue.Equals("linear", StringComparison.OrdinalIgnoreCase))
            return FitModel.Linear;
        if (modifier.RawValue.Equals("exp", StringComparison.OrdinalIgnoreCase))
            return FitModel.Exp;
        if (modifier.RawValue.Equals("power", StringComparison.OrdinalIgnoreCase))
            return FitModel.Power;
        if (modifier.RawValue.Equals("log", StringComparison.OrdinalIgnoreCase))
            return FitModel.Log;

        throw new ParseError(
            $"fit={modifier.RawValue} is not a fit. Use linear, exp, power or log",
            modifier.Column,
            modifier.RawValue,
            EditDistance.Nearest(modifier.RawValue, KnownFits));
    }

    private static void ValidateCombination(FitModel fit, TitleSide dependent, TitleSide regressor)
    {
        if (fit == FitModel.Linear)
            return;

        if (dependent is RankSide || regressor is RankSide)
        {
            var rank = dependent as RankSide ?? (RankSide)regressor;
            throw new ParseError(
                $"fit={ModelName(fit)} cannot be used with {rank.RawName}; a rank is an ordering, not a measured scale",
                rank.Column,
                rank.RawName);
        }

        if (fit is FitModel.Exp or FitModel.Power)
        {
            if (ContainsLn(dependent) || ContainsLn(regressor))
            {
                throw new ParseError(
                    $"fit={ModelName(fit)} cannot be combined with Ln(...); Ln already transforms the value",
                    1,
                    "Ln");
            }
        }

        if (fit == FitModel.Log && ContainsLn(regressor))
        {
            throw new ParseError(
                "fit=log cannot be used on an already-logged x side",
                regressor.Column,
                "Ln");
        }
    }

    public static bool ContainsLn(TitleSide side) => side is ExprSide expr && ContainsLn(expr.Expression);

    private static bool ContainsLn(TitleExpr expr) => expr switch
    {
        CallExpr call => (call.CanonicalName ?? call.RawName).Equals("Ln", StringComparison.OrdinalIgnoreCase)
                         || call.Arguments.Any(ContainsLn),
        UnaryExpr unary => ContainsLn(unary.Operand),
        BinaryExpr binary => ContainsLn(binary.Left) || ContainsLn(binary.Right),
        GroupExpr group => ContainsLn(group.Inner),
        _ => false
    };
}
