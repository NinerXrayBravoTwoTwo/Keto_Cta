using System.Collections.Concurrent;
using System.Linq.Expressions;
using Keto_Cta;

namespace DataMiner.TitleGrammar;

public sealed class CompiledSide
{
    public required string Canonical { get; init; }
    public required bool IsRank { get; init; }
    public RankKind Rank { get; init; }
    public Func<Element, double>? Evaluate { get; init; }
}

public sealed class CompiledTitle
{
    public required ParsedTitle Parsed { get; init; }
    public required CompiledSide Dependent { get; init; }
    public required CompiledSide Regressor { get; init; }

    public bool IsRank => Dependent.IsRank || Regressor.IsRank;

    public (string id, double x, double y) Evaluate(Element element)
    {
        var y = Dependent.IsRank ? 0 : Dependent.Evaluate!(element);
        var x = Regressor.IsRank ? 0 : Regressor.Evaluate!(element);
        return (element.Id, x, y);
    }
}

/// <summary>
/// Compiles each canonical side once with System.Linq.Expressions and caches
/// the result. Parse errors are cached too. Not wired into CreateSelector.
/// </summary>
public static class TitleCompiler
{
    private static readonly ConcurrentDictionary<string, Lazy<CompiledSide>> SideCache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Lazy<ParseCacheEntry>> ParseCache = new(StringComparer.Ordinal);

    public static CompiledTitle Compile(string title, TitleContext? context = null)
    {
        context ??= TitleContext.CurrentStudy;
        var parsed = ParseCached(title, context);
        return new CompiledTitle
        {
            Parsed = parsed,
            Dependent = CompileSide(parsed.Dependent, parsed.CanonicalDependent),
            Regressor = CompileSide(parsed.Regressor, parsed.CanonicalRegressor)
        };
    }

    public static bool TryCompile(string title, out CompiledTitle? compiled, out ParseError? error, TitleContext? context = null)
    {
        try
        {
            compiled = Compile(title, context);
            error = null;
            return true;
        }
        catch (ParseError ex)
        {
            compiled = null;
            error = ex;
            return false;
        }
    }

    public static void ClearCache()
    {
        SideCache.Clear();
        ParseCache.Clear();
    }

    public static int CachedSideCount => SideCache.Count;

    private static ParsedTitle ParseCached(string title, TitleContext context)
    {
        var key = title + "\n" + context.VisitCount;
        var lazy = ParseCache.GetOrAdd(key, _ => new Lazy<ParseCacheEntry>(() =>
        {
            try
            {
                return new ParseCacheEntry(TitleLanguage.Parse(title, context), null);
            }
            catch (ParseError error)
            {
                return new ParseCacheEntry(null, error);
            }
        }));

        var entry = lazy.Value;
        if (entry.Error is not null)
            throw entry.Error;
        return entry.Parsed!;
    }

    private static CompiledSide CompileSide(TitleSide side, string canonical)
    {
        var lazy = SideCache.GetOrAdd(canonical, _ => new Lazy<CompiledSide>(() => BuildSide(side, canonical)));
        return lazy.Value;
    }

    private static CompiledSide BuildSide(TitleSide side, string canonical)
    {
        if (side is RankSide rank)
        {
            return new CompiledSide
            {
                Canonical = canonical,
                IsRank = true,
                Rank = rank.Rank
            };
        }

        var exprSide = (ExprSide)side;
        var parameter = Expression.Parameter(typeof(Element), "e");
        var body = CompileExpr(exprSide.Expression, parameter, rawTd: false);
        var lambda = Expression.Lambda<Func<Element, double>>(body, parameter);
        return new CompiledSide
        {
            Canonical = canonical,
            IsRank = false,
            Evaluate = lambda.Compile()
        };
    }

    private static Expression CompileExpr(TitleExpr expr, ParameterExpression element, bool rawTd)
    {
        switch (expr)
        {
            case NumberExpr number:
                return Expression.Constant(number.Value, typeof(double));

            case VariableExpr variable:
                return CompileVariable(variable, element);

            case UnaryExpr { Operator: UnaryOperator.Plus } unary:
                return CompileExpr(unary.Operand, element, rawTd);

            case UnaryExpr unary:
                return Expression.Negate(CompileExpr(unary.Operand, element, rawTd));

            case BinaryExpr binary:
                return CompileBinary(binary, element);

            case GroupExpr group:
                return CompileExpr(group.Inner, element, rawTd);

            case CallExpr call:
                return CompileCall(call, element, rawTd);

            default:
                throw new InvalidOperationException("Unknown expression node.");
        }
    }

    private static Expression CompileVariable(VariableExpr variable, ParameterExpression element)
    {
        var visit = Expression.Constant(variable.VisitIndex ?? 0);
        var name = Expression.Constant(variable.CanonicalName ?? variable.RawName);
        if (variable.Set is null)
        {
            return Expression.Call(
                typeof(TitleRuntime).GetMethod(nameof(TitleRuntime.ReadVariable))!,
                element,
                name,
                visit);
        }

        return Expression.Call(
            typeof(TitleRuntime).GetMethod(nameof(TitleRuntime.ReadSetVariable))!,
            element,
            Expression.Constant(variable.Set.CanonicalName ?? variable.Set.RawName),
            name,
            visit);
    }

    private static Expression CompileBinary(BinaryExpr binary, ParameterExpression element)
    {
        var left = CompileExpr(binary.Left, element, rawTd: false);
        var right = CompileExpr(binary.Right, element, rawTd: false);
        return binary.Operator switch
        {
            BinaryOperator.Add => Expression.Add(left, right),
            BinaryOperator.Subtract => Expression.Subtract(left, right),
            BinaryOperator.Multiply => Expression.Multiply(left, right),
            BinaryOperator.Divide => Expression.Call(
                typeof(TitleRuntime).GetMethod(nameof(TitleRuntime.Divide))!,
                left,
                right),
            BinaryOperator.Power => Expression.Power(left, right),
            _ => throw new InvalidOperationException("Unknown operator.")
        };
    }

    private static Expression CompileCall(CallExpr call, ParameterExpression element, bool rawTd)
    {
        var name = call.CanonicalName ?? call.RawName;
        if (name == "Ln")
        {
            var arg = Unwrap(call.Arguments[0]);
            if (arg is CallExpr tdCall && (tdCall.CanonicalName ?? tdCall.RawName) == "Td")
            {
                var raw = CompileTd(tdCall, element, raw: true);
                return Expression.Call(
                    typeof(MathUtils).GetMethod(nameof(MathUtils.Ln), [typeof(double), typeof(double), typeof(double)])!,
                    raw,
                    Expression.Constant(1.0),
                    Expression.Constant(Math.E));
            }

            var value = CompileExpr(call.Arguments[0], element, rawTd: false);
            return Expression.Call(
                typeof(MathUtils).GetMethod(nameof(MathUtils.Ln), [typeof(double), typeof(double), typeof(double)])!,
                value,
                Expression.Constant(1.0),
                Expression.Constant(Math.E));
        }

        if (name == "Td")
            return CompileTd(call, element, raw: rawTd);

        if (name == "Predict")
        {
            return Expression.Call(
                typeof(TitleRuntime).GetMethod(nameof(TitleRuntime.Predict))!,
                CompileExpr(call.Arguments[0], element, false),
                CompileExpr(call.Arguments[1], element, false),
                CompileExpr(call.Arguments[2], element, false),
                CompileExpr(call.Arguments[3], element, false));
        }

        if (name is "Min" or "Max")
        {
            var method = typeof(TitleRuntime).GetMethod(name == "Min" ? nameof(TitleRuntime.Min) : nameof(TitleRuntime.Max))!;
            Expression acc = CompileExpr(call.Arguments[0], element, false);
            for (var i = 1; i < call.Arguments.Count; i++)
                acc = Expression.Call(method, acc, CompileExpr(call.Arguments[i], element, false));
            return acc;
        }

        throw new InvalidOperationException($"No compile rule for function '{name}'.");
    }

    private static Expression CompileTd(CallExpr call, ParameterExpression element, bool raw)
    {
        return Expression.Call(
            typeof(TitleRuntime).GetMethod(raw ? nameof(TitleRuntime.TdRaw) : nameof(TitleRuntime.Td))!,
            CompileExpr(call.Arguments[0], element, false),
            CompileExpr(call.Arguments[1], element, false),
            CompileExpr(call.Arguments[2], element, false));
    }

    private static TitleExpr Unwrap(TitleExpr expr)
    {
        while (expr is GroupExpr group)
            expr = group.Inner;
        return expr;
    }

    private sealed record ParseCacheEntry(ParsedTitle? Parsed, ParseError? Error);
}
