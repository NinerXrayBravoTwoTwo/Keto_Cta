using System.Globalization;
using System.Text;

namespace DataMiner.TitleGrammar;

public static class CanonicalPrinter
{
    public static string PrintTitle(TitleSide dependent, TitleSide regressor)
        => PrintSide(dependent) + " vs. " + PrintSide(regressor);

    public static string PrintSide(TitleSide side) => side switch
    {
        RankSide { Rank: RankKind.RankA } => "RankA",
        RankSide { Rank: RankKind.RankD } => "RankD",
        ExprSide expr => PrintExpr(expr.Expression, parentPrec: 0, rightChild: false),
        _ => throw new InvalidOperationException("Unknown title side.")
    };

    public static string PrintExpr(TitleExpr expr)
        => PrintExpr(expr, parentPrec: 0, rightChild: false);

    private static string PrintExpr(TitleExpr expr, int parentPrec, bool rightChild)
    {
        switch (expr)
        {
            case NumberExpr number:
                return FormatNumber(number.Value);

            case VariableExpr variable:
                return PrintVariable(variable);

            case CallExpr call:
            {
                var name = call.CanonicalName ?? call.RawName;
                var args = string.Join(", ", call.Arguments.Select(arg => PrintExpr(arg, 0, false)));
                return name + "(" + args + ")";
            }

            case GroupExpr group:
                return PrintExpr(group.Inner, parentPrec, rightChild);

            case UnaryExpr { Operator: UnaryOperator.Plus } unary:
                return PrintExpr(unary.Operand, parentPrec, rightChild);

            case UnaryExpr unary:
            {
                var inner = PrintExpr(unary.Operand, parentPrec: 0, rightChild: false);
                if (NeedsUnaryParens(unary.Operand))
                    inner = "(" + inner + ")";
                var text = "-" + inner;
                const int unaryPrec = 3;
                if (parentPrec == 4 && rightChild)
                    return text;
                return NeedParens(unaryPrec, parentPrec, rightChild, associativeRight: false) ? "(" + text + ")" : text;
            }

            case BinaryExpr binary:
            {
                var prec = Precedence(binary.Operator);
                var rightAssoc = binary.Operator == BinaryOperator.Power;
                var left = PrintExpr(binary.Left, prec, rightChild: false);
                var right = PrintExpr(binary.Right, prec, rightChild: true);
                var text = left + OperatorText(binary.Operator) + right;
                if (NeedParens(prec, parentPrec, rightChild, rightAssoc))
                    return "(" + text + ")";
                if (binary.Operator == BinaryOperator.Power && binary.Left is UnaryExpr)
                    return "(" + text + ")";
                return text;
            }

            default:
                throw new InvalidOperationException("Unknown expression node.");
        }
    }

    private static string PrintVariable(VariableExpr variable)
    {
        var name = variable.CanonicalName ?? variable.RawName;
        var visit = variable.VisitIndex ?? 0;
        var measure = name + visit.ToString(CultureInfo.InvariantCulture);
        if (variable.Set is null)
            return measure;

        var set = variable.Set.CanonicalName ?? variable.Set.RawName;
        return set + "[" + variable.Set.TransitionIndex.ToString(CultureInfo.InvariantCulture) + "]." + measure;
    }

    /// <summary>
    /// Binary operators print with one space on each side, except '/' which the
    /// design note examples write without spaces (Cac1/Cac0).
    /// </summary>
    private static string OperatorText(BinaryOperator op) => op switch
    {
        BinaryOperator.Add => " + ",
        BinaryOperator.Subtract => " - ",
        BinaryOperator.Multiply => " * ",
        BinaryOperator.Divide => "/",
        BinaryOperator.Power => " ^ ",
        _ => throw new ArgumentOutOfRangeException(nameof(op), op, null)
    };

    private static int Precedence(BinaryOperator op) => op switch
    {
        BinaryOperator.Add or BinaryOperator.Subtract => 1,
        BinaryOperator.Multiply or BinaryOperator.Divide => 2,
        BinaryOperator.Power => 4,
        _ => 0
    };

    private static bool NeedsUnaryParens(TitleExpr operand)
    {
        operand = Unwrap(operand);
        return operand is BinaryExpr binary && binary.Operator != BinaryOperator.Power
               || operand is UnaryExpr;
    }

    private static TitleExpr Unwrap(TitleExpr expr)
    {
        while (expr is GroupExpr group)
            expr = group.Inner;
        return expr;
    }

    private static bool NeedParens(int prec, int parentPrec, bool rightChild, bool associativeRight)
    {
        if (parentPrec == 0)
            return false;
        if (prec < parentPrec)
            return true;
        if (prec > parentPrec)
            return false;
        return rightChild ? !associativeRight : associativeRight;
    }

    public static string FormatNumber(double value)
    {
        if (double.IsNaN(value))
            return "NaN";
        if (double.IsPositiveInfinity(value))
            return "Infinity";
        if (double.IsNegativeInfinity(value))
            return "-Infinity";

        var text = value.ToString("G17", CultureInfo.InvariantCulture);
        if (text.Contains('E', StringComparison.Ordinal))
            text = text.Replace("E+", "E", StringComparison.Ordinal);
        if (text.Contains('e', StringComparison.Ordinal))
            text = text.Replace("e+", "e", StringComparison.Ordinal);

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var roundTrip) &&
            roundTrip.Equals(value))
        {
            var shorter = value.ToString("G15", CultureInfo.InvariantCulture);
            if (double.TryParse(shorter, NumberStyles.Float, CultureInfo.InvariantCulture, out var again) &&
                again.Equals(value))
                text = shorter;
        }

        return text;
    }
}
