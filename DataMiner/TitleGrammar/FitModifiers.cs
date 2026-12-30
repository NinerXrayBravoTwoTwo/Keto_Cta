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
        suffix += OffsetText(fit);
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

        return decoration + OffsetText(fit);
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
        return ModelName(fit.Model) + OffsetText(fit);
    }

    /// <summary>
    /// Canonical offset text, including the leading space, or empty when the
    /// fit has no offset. Unequal power offsets stay in the explicit +xa +ya form.
    /// </summary>
    public static string OffsetText(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        if (!fit.HasOffset)
            return "";

        string text;
        if (fit.Model == FitModel.Power &&
            fit.OffsetX is double ax &&
            fit.OffsetY is double ay &&
            ax != ay)
        {
            text = " +x" + FormatOffset(ax) + " +y" + FormatOffset(ay);
        }
        else
        {
            var a = fit.OffsetX ?? fit.OffsetY
                ?? throw new InvalidOperationException("An offset fit needs OffsetX or OffsetY.");
            text = " +" + FormatOffset(a);
        }

        if (fit.Unsigned)
            text += " unsigned";
        return text;
    }

    private static FitSpec ParseFit(TitleModifier modifier)
    {
        var model = ParseModel(modifier);
        if (modifier.OffsetForm == OffsetForm.None && !modifier.Unsigned)
            return new FitSpec(model);

        if (model == FitModel.Linear)
        {
            throw new ParseError(
                "fit=linear takes no offset",
                modifier.OffsetColumn == 0 ? modifier.Column : modifier.OffsetColumn,
                modifier.RawValue);
        }

        if (modifier.OffsetForm == OffsetForm.None)
        {
            throw new ParseError(
                "unsigned needs +a, for example fit=exp +0.5 unsigned",
                modifier.Column,
                modifier.RawValue);
        }

        ValidateOffsetValue(modifier.OffsetX, modifier.OffsetColumn, modifier.OffsetToken ?? modifier.RawValue);
        if (modifier.OffsetForm is OffsetForm.Pair or OffsetForm.AxisXY or OffsetForm.AxisY)
        {
            var column = modifier.OffsetForm == OffsetForm.AxisY
                ? modifier.OffsetColumn
                : modifier.OffsetYColumn == 0 ? modifier.OffsetColumn : modifier.OffsetYColumn;
            var token = modifier.OffsetForm == OffsetForm.AxisY
                ? modifier.OffsetToken ?? modifier.RawValue
                : modifier.OffsetYToken ?? modifier.RawValue;
            ValidateOffsetValue(modifier.OffsetY, column, token);
        }

        var fit = BindOffsets(model, modifier);
        RejectZeroWithoutUnsigned(fit, modifier);
        return fit;
    }

    private static FitSpec BindOffsets(FitModel model, TitleModifier modifier)
    {
        switch (model)
        {
            case FitModel.Power:
                return BindPower(modifier);
            case FitModel.Exp:
                return BindSingleAxis(modifier, axis: 'y');
            case FitModel.Log:
                return BindSingleAxis(modifier, axis: 'x');
            default:
                throw new ParseError(
                    "fit=linear takes no offset",
                    modifier.OffsetColumn == 0 ? modifier.Column : modifier.OffsetColumn,
                    modifier.RawValue);
        }
    }

    private static FitSpec BindPower(TitleModifier modifier)
    {
        if (modifier.OffsetForm is OffsetForm.AxisX or OffsetForm.AxisY)
        {
            throw new ParseError(
                "power needs both +xa and +ya, or a single +a",
                modifier.OffsetColumn,
                modifier.OffsetToken ?? modifier.RawValue);
        }

        if (modifier.OffsetX is not double ax || modifier.OffsetY is not double ay)
        {
            throw new ParseError(
                "power needs both +xa and +ya, or a single +a",
                modifier.OffsetColumn,
                modifier.OffsetToken ?? modifier.RawValue);
        }

        return new FitSpec(FitModel.Power, ax, ay, modifier.Unsigned);
    }

    private static FitSpec BindSingleAxis(TitleModifier modifier, char axis)
    {
        if (modifier.OffsetForm == OffsetForm.Pair)
        {
            throw new ParseError(
                $"fit={ (axis == 'x' ? "log" : "exp") } takes a single +a, not +a:b",
                modifier.OffsetColumn,
                modifier.OffsetToken ?? modifier.RawValue);
        }

        if (modifier.OffsetForm == OffsetForm.AxisXY)
        {
            throw new ParseError(
                axis == 'x'
                    ? "fit=log takes only +xa, not +ya"
                    : "fit=exp takes only +ya, not +xa",
                modifier.OffsetYColumn == 0 ? modifier.OffsetColumn : modifier.OffsetYColumn,
                modifier.OffsetYToken ?? modifier.OffsetToken ?? modifier.RawValue);
        }

        if (axis == 'x' && modifier.OffsetForm == OffsetForm.AxisY)
        {
            throw new ParseError(
                "fit=log takes only +xa, not +ya",
                modifier.OffsetColumn,
                modifier.OffsetToken ?? modifier.RawValue);
        }

        if (axis == 'y' && modifier.OffsetForm == OffsetForm.AxisX)
        {
            throw new ParseError(
                "fit=exp takes only +ya, not +xa",
                modifier.OffsetColumn,
                modifier.OffsetToken ?? modifier.RawValue);
        }

        var value = axis == 'x'
            ? modifier.OffsetX ?? modifier.OffsetY
            : modifier.OffsetY ?? modifier.OffsetX;
        if (value is not double a)
        {
            throw new ParseError(
                "unsigned needs +a, for example fit=exp +0.5 unsigned",
                modifier.Column,
                modifier.RawValue);
        }

        return axis == 'x'
            ? new FitSpec(FitModel.Log, a, null, modifier.Unsigned)
            : new FitSpec(FitModel.Exp, null, a, modifier.Unsigned);
    }

    private static void ValidateOffsetValue(double? value, int column, string token)
    {
        if (value is not double a)
            return;

        if (!double.IsFinite(a))
        {
            throw new ParseError(
                "a must be finite",
                column == 0 ? 1 : column,
                token);
        }

        if (a < 0)
        {
            throw new ParseError(
                "a must not be negative",
                column == 0 ? 1 : column,
                token);
        }
    }

    private static void RejectZeroWithoutUnsigned(FitSpec fit, TitleModifier modifier)
    {
        if (fit.Unsigned)
            return;

        if (fit.OffsetX is 0)
        {
            throw new ParseError(
                "signed offset needs a > 0; use +0 unsigned for the unsigned form",
                ZeroColumn(modifier, xAxis: true),
                "0");
        }

        if (fit.OffsetY is 0)
        {
            throw new ParseError(
                "signed offset needs a > 0; use +0 unsigned for the unsigned form",
                ZeroColumn(modifier, xAxis: false),
                "0");
        }
    }

    private static int ZeroColumn(TitleModifier modifier, bool xAxis)
    {
        if (!xAxis && modifier.OffsetYColumn != 0)
            return modifier.OffsetYColumn;
        return modifier.OffsetColumn == 0 ? modifier.Column : modifier.OffsetColumn;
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
