namespace DataMiner.TitleGrammar;

internal static class TitleResolver
{
    public static TitleSide Resolve(TitleSide side, TitleContext context)
    {
        return side switch
        {
            RankSide rank => rank,
            ExprSide expr => new ExprSide
            {
                Column = expr.Column,
                Expression = ResolveExpr(expr.Expression, context, insideLn: false)
            },
            _ => throw new InvalidOperationException("Unknown title side.")
        };
    }

    private static TitleExpr ResolveExpr(TitleExpr expr, TitleContext context, bool insideLn)
    {
        switch (expr)
        {
            case NumberExpr number:
                return number;

            case VariableExpr variable:
                return ResolveVariable(variable, context);

            case CallExpr call:
                return ResolveCall(call, context);

            case UnaryExpr unary:
                return unary with { Operand = ResolveExpr(unary.Operand, context, insideLn) };

            case BinaryExpr binary:
                return binary with
                {
                    Left = ResolveExpr(binary.Left, context, insideLn),
                    Right = ResolveExpr(binary.Right, context, insideLn)
                };

            case GroupExpr group:
                return group with { Inner = ResolveExpr(group.Inner, context, insideLn) };

            default:
                throw new InvalidOperationException("Unknown expression node.");
        }
    }

    private static VariableExpr ResolveVariable(VariableExpr variable, TitleContext context)
    {
        SetRef? set = null;
        if (variable.Set is not null)
        {
            if (!context.SetLookup.TryGetValue(variable.Set.RawName, out var setCanonical))
            {
                throw new ParseError(
                    $"unknown set '{variable.Set.RawName}'",
                    variable.Set.Column,
                    variable.Set.RawName,
                    EditDistance.Nearest(variable.Set.RawName, context.SetNames));
            }

            if (variable.Set.TransitionIndex != 0)
            {
                throw new ParseError(
                    $"set '{setCanonical}[{variable.Set.TransitionIndex}]' is not defined; this dataset has transition 0 (visits 0 to 1)",
                    variable.Set.Column,
                    variable.Set.RawName);
            }

            set = variable.Set with { CanonicalName = setCanonical };
        }

        string rawName;
        int visit;
        if (variable.VisitIndex is int bracketVisit)
        {
            rawName = variable.RawName;
            visit = bracketVisit;
        }
        else
        {
            OldShorthand.StripTrailingDigits(variable.RawName, out rawName, out var trailing);
            if (trailing is null)
            {
                var hint = OldShorthand.Hint(variable.RawName, context);
                if (hint is not null)
                {
                    throw new ParseError(
                        $"'{variable.RawName}' is old shorthand; write {hint}.",
                        variable.Column,
                        variable.RawName);
                }

                if (context.VariableLookup.ContainsKey(variable.RawName))
                {
                    var example0 = context.VariableLookup[variable.RawName] + "0";
                    var example1 = context.VisitCount > 1
                        ? " or " + context.VariableLookup[variable.RawName] + "1"
                        : "";
                    throw new ParseError(
                        $"'{variable.RawName}' needs a visit number, for example {example0}{example1}.",
                        variable.Column,
                        variable.RawName);
                }

                throw UnknownVariable(variable.RawName, variable.Column, context);
            }

            visit = trailing.Value;
        }

        if (!context.VariableLookup.TryGetValue(rawName, out var canonical))
        {
            var hint = OldShorthand.Hint(variable.RawName, context);
            if (hint is not null)
            {
                throw new ParseError(
                    $"'{variable.RawName}' is old shorthand; write {hint}.",
                    variable.Column,
                    variable.RawName);
            }

            throw UnknownVariable(variable.RawName, variable.Column, context);
        }

        if (visit < 0 || visit >= context.VisitCount)
        {
            var visits = string.Join(" and ", Enumerable.Range(0, context.VisitCount));
            throw new ParseError(
                $"'{canonical}{visit}' has no visit {visit}; this dataset has visits {visits}.",
                variable.Column,
                variable.RawName);
        }

        return variable with
        {
            CanonicalName = canonical,
            VisitIndex = visit,
            Set = set
        };
    }

    private static CallExpr ResolveCall(CallExpr call, TitleContext context)
    {
        if (call.RawName.Equals("GeoMean", StringComparison.OrdinalIgnoreCase))
        {
            throw new ParseError(
                "GeoMean is not a function. Use (a * b)^0.5",
                call.Column,
                call.RawName);
        }

        if (call.RawName.Equals("Sqrt", StringComparison.OrdinalIgnoreCase) ||
            call.RawName.Equals("Root", StringComparison.OrdinalIgnoreCase))
        {
            throw new ParseError(
                $"{call.RawName} is not a function. Use y ^ 0.5 or y ^ (1 / x)",
                call.Column,
                call.RawName);
        }

        if (call.RawName.Equals("Abs", StringComparison.OrdinalIgnoreCase) ||
            call.RawName.Equals("Delta", StringComparison.OrdinalIgnoreCase))
        {
            throw new ParseError(
                $"{call.RawName} is not a function",
                call.Column,
                call.RawName,
                EditDistance.Nearest(call.RawName, FunctionTable.Names));
        }

        var spec = FunctionTable.Find(call.RawName);
        if (spec is null)
        {
            throw new ParseError(
                $"unknown function '{call.RawName}'",
                call.Column,
                call.RawName,
                EditDistance.Nearest(call.RawName, FunctionTable.Names));
        }

        if (!spec.Accepts(call.Arguments.Count))
        {
            var message = spec.ArityKind == FunctionArityKind.Variadic
                ? $"{spec.Name} needs at least {spec.MinArity} arguments, got {call.Arguments.Count}."
                : $"{spec.Name} expects {spec.MinArity} argument{(spec.MinArity == 1 ? "" : "s")}, got {call.Arguments.Count}.";
            throw new ParseError(message, call.Column, call.RawName);
        }

        var resolvedArgs = call.Arguments
            .Select(arg => ResolveExpr(arg, context, insideLn: spec.Name == "Ln"))
            .ToArray();

        if (spec.Name == "Ln")
            RejectConstantInsideLn(resolvedArgs[0], call.Column);

        return call with { CanonicalName = spec.Name, Arguments = resolvedArgs };
    }

    /// <summary>
    /// Jill, Dec 19, 2026, question 14: Ln(item) is already ln(|item| + 1), so a
    /// constant added directly inside Ln is rejected.
    /// </summary>
    private static void RejectConstantInsideLn(TitleExpr argument, int lnColumn)
    {
        var inner = Unwrap(argument);
        if (inner is BinaryExpr { Operator: BinaryOperator.Add or BinaryOperator.Subtract } binary &&
            (ContainsNumber(binary.Left) || ContainsNumber(binary.Right)))
        {
            throw new ParseError(
                "a constant added directly inside Ln is rejected; Ln already computes ln(|item| + 1)",
                lnColumn,
                "Ln");
        }
    }

    private static bool ContainsNumber(TitleExpr expr)
    {
        expr = Unwrap(expr);
        return expr switch
        {
            NumberExpr => true,
            UnaryExpr unary => ContainsNumber(unary.Operand),
            _ => false
        };
    }

    private static TitleExpr Unwrap(TitleExpr expr)
    {
        while (expr is GroupExpr group)
            expr = group.Inner;
        return expr;
    }

    private static ParseError UnknownVariable(string name, int column, TitleContext context)
    {
        var candidates = context.VisitVariables()
            .Concat(FunctionTable.Names)
            .Concat(["RankA", "RankD"]);
        return new ParseError(
            $"unknown variable '{name}'",
            column,
            name,
            EditDistance.Nearest(name, candidates));
    }
}
