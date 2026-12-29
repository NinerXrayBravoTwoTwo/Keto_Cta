namespace DataMiner.TitleGrammar;

internal sealed class TitleParser
{
    private readonly TitleLexer _lexer;
    private LexToken _current;

    public TitleParser(string source)
    {
        _lexer = new TitleLexer(source);
        _current = _lexer.Next();
    }

    public (TitleSide Dependent, TitleSide Regressor, IReadOnlyList<TitleModifier> Modifiers) ParseTitle()
    {
        var dependent = ParseSide();
        ExpectVs();
        var regressor = ParseSide();
        var modifiers = ParseModifiers();
        if (_current.Kind != TokenKind.End)
            throw Error("unexpected text after the title", _current);

        if (dependent is RankSide && regressor is RankSide)
            throw new ParseError("at most one side may be RankA or RankD", dependent.Column, RankName(dependent));

        return (dependent, regressor, modifiers);
    }

    private IReadOnlyList<TitleModifier> ParseModifiers()
    {
        if (_current.Kind != TokenKind.Pipe)
            return [];

        var pipe = _current;
        Advance();
        if (_current.Kind == TokenKind.End)
            throw new ParseError("expected a modifier after '|'", pipe.Column, "|");

        var modifiers = new List<TitleModifier>();
        modifiers.Add(ParseModifier());
        while (_current.Kind == TokenKind.Comma)
        {
            Advance();
            if (_current.Kind == TokenKind.End)
                throw Error("expected a modifier after ','", _current);
            modifiers.Add(ParseModifier());
        }

        return modifiers;
    }

    private TitleModifier ParseModifier()
    {
        if (_current.Kind != TokenKind.Identifier)
            throw Error("expected a modifier name", _current);

        var name = _current;
        Advance();
        if (_current.Kind != TokenKind.Equals)
            throw new ParseError($"modifier '{name.Text}' needs a value, for example fit=exp", name.Column, name.Text);

        Advance();
        if (_current.Kind is not (TokenKind.Identifier or TokenKind.Number))
            throw new ParseError($"modifier '{name.Text}' needs a value, for example fit=exp", name.Column, name.Text);

        var value = _current;
        Advance();

        double? offset = null;
        var unsigned = false;
        var offsetColumn = 0;

        if (_current.Kind == TokenKind.Minus)
        {
            throw new ParseError(
                "a must not be negative",
                _current.Column,
                _current.Text);
        }

        if (_current.Kind == TokenKind.Identifier &&
            _current.Text.Equals("unsigned", StringComparison.OrdinalIgnoreCase))
        {
            throw new ParseError(
                "unsigned needs +a, for example fit=exp +0.5 unsigned",
                _current.Column,
                _current.Text);
        }

        if (_current.Kind == TokenKind.Plus)
        {
            var plus = _current;
            Advance();
            offsetColumn = plus.Column;
            offset = ReadOffsetValue(plus);
        }

        if (_current.Kind == TokenKind.Plus)
            throw new ParseError("offset '+a' is given twice", _current.Column, _current.Text);

        if (_current.Kind == TokenKind.Identifier &&
            _current.Text.Equals("unsigned", StringComparison.OrdinalIgnoreCase))
        {
            if (offset is null)
            {
                throw new ParseError(
                    "unsigned needs +a, for example fit=exp +0.5 unsigned",
                    _current.Column,
                    _current.Text);
            }

            unsigned = true;
            Advance();
            if (_current.Kind == TokenKind.Identifier &&
                _current.Text.Equals("unsigned", StringComparison.OrdinalIgnoreCase))
            {
                throw new ParseError("'unsigned' is given twice", _current.Column, _current.Text);
            }
        }

        if (_current.Kind is not (TokenKind.End or TokenKind.Comma))
        {
            throw new ParseError(
                $"unknown trailing token '{_current.Text}' after the fit modifier",
                _current.Column,
                _current.Text);
        }

        return new TitleModifier
        {
            RawName = name.Text,
            RawValue = value.Text,
            Column = name.Column,
            Offset = offset,
            Unsigned = unsigned,
            OffsetColumn = offsetColumn
        };
    }

    private double ReadOffsetValue(LexToken plus)
    {
        if (_current.Kind == TokenKind.Number)
        {
            if (_current.LeadingBlank)
            {
                throw new ParseError(
                    "write the offset with '+' directly before the number, for example +0.5",
                    plus.Column,
                    plus.Text);
            }

            var value = _current.Number;
            var token = _current;
            Advance();
            if (!double.IsFinite(value))
                throw new ParseError("a must be finite", token.Column, token.Text);
            return value;
        }

        if (_current.Kind == TokenKind.Identifier &&
            (_current.Text.Equals("NaN", StringComparison.OrdinalIgnoreCase) ||
             _current.Text.Equals("Infinity", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ParseError("a must be finite", _current.Column, _current.Text);
        }

        throw new ParseError(
            "expected a finite number after '+', for example +0.5",
            _current.Kind == TokenKind.End ? plus.Column : _current.Column,
            _current.Kind == TokenKind.End ? plus.Text : _current.Text);
    }

    public TitleSide ParseSide()
    {
        if (_current.Kind == TokenKind.Identifier && IsRank(_current.Text, out var rank))
        {
            var token = _current;
            Advance();
            return new RankSide { Column = token.Column, Rank = rank, RawName = token.Text };
        }

        var expr = ParseExpr();
        return new ExprSide { Column = expr.Column, Expression = expr };
    }

    private TitleExpr ParseExpr() => ParseSum();

    private TitleExpr ParseSum()
    {
        var left = ParseProduct();
        while (_current.Kind is TokenKind.Plus or TokenKind.Minus)
        {
            var op = _current.Kind == TokenKind.Plus ? BinaryOperator.Add : BinaryOperator.Subtract;
            var column = _current.Column;
            Advance();
            var right = ParseProduct();
            left = new BinaryExpr { Column = column, Operator = op, Left = left, Right = right };
        }

        return left;
    }

    private TitleExpr ParseProduct()
    {
        var left = ParseUnary();
        while (_current.Kind is TokenKind.Star or TokenKind.Slash)
        {
            var op = _current.Kind == TokenKind.Star ? BinaryOperator.Multiply : BinaryOperator.Divide;
            var column = _current.Column;
            Advance();
            var right = ParseUnary();
            left = new BinaryExpr { Column = column, Operator = op, Left = left, Right = right };
        }

        return left;
    }

    private TitleExpr ParseUnary()
    {
        if (_current.Kind is TokenKind.Plus or TokenKind.Minus)
        {
            var op = _current.Kind == TokenKind.Plus ? UnaryOperator.Plus : UnaryOperator.Minus;
            var column = _current.Column;
            Advance();
            var operand = ParsePower();
            return new UnaryExpr { Column = column, Operator = op, Operand = operand };
        }

        return ParsePower();
    }

    private TitleExpr ParsePower()
    {
        var left = ParsePrimary();
        if (_current.Kind != TokenKind.Caret)
            return left;

        var column = _current.Column;
        Advance();
        var right = ParseUnary();
        return new BinaryExpr { Column = column, Operator = BinaryOperator.Power, Left = left, Right = right };
    }

    private TitleExpr ParsePrimary()
    {
        if (_current.Kind == TokenKind.Number)
        {
            var token = _current;
            Advance();
            return new NumberExpr { Column = token.Column, Value = token.Number, Lexeme = token.Text };
        }

        if (_current.Kind == TokenKind.LParen)
        {
            var column = _current.Column;
            Advance();
            var inner = ParseExpr();
            Expect(TokenKind.RParen, "expected ')'");
            return new GroupExpr { Column = column, Inner = inner };
        }

        if (_current.Kind == TokenKind.Identifier)
            return ParseName();

        throw Error("expected a number, variable, function call, or '('", _current);
    }

    private TitleExpr ParseName()
    {
        if (LooksLikeSetRef())
            return ParseSetVariable();

        var token = _current;
        Advance();
        if (_current.Kind == TokenKind.LParen)
            return ParseCall(token);

        return new VariableExpr { Column = token.Column, RawName = token.Text };
    }

    private TitleExpr ParseCall(LexToken name)
    {
        Expect(TokenKind.LParen, "expected '('");
        var args = new List<TitleExpr>();
        if (_current.Kind != TokenKind.RParen)
        {
            args.Add(ParseExpr());
            while (_current.Kind == TokenKind.Comma)
            {
                Advance();
                args.Add(ParseExpr());
            }
        }

        Expect(TokenKind.RParen, "expected ')'");
        return new CallExpr { Column = name.Column, RawName = name.Text, Arguments = args };
    }

    private bool LooksLikeSetRef()
    {
        if (_current.Kind != TokenKind.Identifier)
            return false;

        var savedIndex = _lexer.Index;
        var savedCurrent = _current;
        try
        {
            Advance();
            while (_current.Kind == TokenKind.Minus)
            {
                Advance();
                if (_current.Kind != TokenKind.Identifier)
                    return false;
                Advance();
            }

            return _current.Kind == TokenKind.LBracket;
        }
        finally
        {
            _lexer.Index = savedIndex;
            _current = savedCurrent;
        }
    }

    private TitleExpr ParseSetVariable()
    {
        var column = _current.Column;
        var name = ReadSetName();
        Expect(TokenKind.LBracket, "expected '[' after the set name");
        if (_current.Kind != TokenKind.Number ||
            !int.TryParse(_current.Text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var transition))
            throw Error("set transition index must be an integer", _current);
        Advance();
        Expect(TokenKind.RBracket, "expected ']' after the set transition index");
        Expect(TokenKind.Dot, "expected '.' after the set reference");
        if (_current.Kind != TokenKind.Identifier)
            throw Error("expected a measure name after '.'", _current);

        var measure = _current;
        Advance();
        int? visit = null;
        if (_current.Kind == TokenKind.LBracket)
        {
            Advance();
            if (_current.Kind != TokenKind.Number ||
                !int.TryParse(_current.Text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var visitIndex))
                throw Error("visit index must be an integer", _current);
            visit = visitIndex;
            Advance();
            Expect(TokenKind.RBracket, "expected ']' after the visit index");
        }

        return new VariableExpr
        {
            Column = column,
            RawName = measure.Text,
            VisitIndex = visit,
            Set = new SetRef
            {
                RawName = name,
                TransitionIndex = transition,
                Column = column
            }
        };
    }

    private string ReadSetName()
    {
        if (_current.Kind != TokenKind.Identifier)
            throw Error("expected a set name", _current);

        var name = _current.Text;
        Advance();
        while (_current.Kind == TokenKind.Minus)
        {
            Advance();
            if (_current.Kind != TokenKind.Identifier)
                throw Error("expected a name after '-' in the set name", _current);
            name += "-" + _current.Text;
            Advance();
        }

        return name;
    }

    private void ExpectVs()
    {
        if (_current.Kind != TokenKind.Identifier ||
            !_current.Text.Equals("vs", StringComparison.OrdinalIgnoreCase))
            throw Error("expected 'vs' or 'vs.' between the two sides, with a blank on each side", _current);

        if (!_current.LeadingBlank)
            throw Error("expected a blank before 'vs'", _current);

        Advance();
        if (_current.Kind == TokenKind.Dot)
        {
            if (_current.LeadingBlank)
                throw Error("'.' after vs must follow immediately, as in 'vs.'", _current);
            Advance();
        }

        if (_current.Kind == TokenKind.End)
            throw Error("expected a regressor after 'vs'", _current);

        if (!_current.LeadingBlank)
            throw Error("expected a blank after 'vs'", _current);
    }

    private void Expect(TokenKind kind, string message)
    {
        if (_current.Kind != kind)
            throw Error(message, _current);
        Advance();
    }

    private void Advance() => _current = _lexer.Next();

    private static ParseError Error(string message, LexToken token)
        => new(message, token.Column == 0 ? 1 : token.Column, token.Text);

    private static bool IsRank(string text, out RankKind rank)
    {
        if (text.Equals("RankA", StringComparison.OrdinalIgnoreCase))
        {
            rank = RankKind.RankA;
            return true;
        }

        if (text.Equals("RankD", StringComparison.OrdinalIgnoreCase))
        {
            rank = RankKind.RankD;
            return true;
        }

        rank = RankKind.None;
        return false;
    }

    private static string RankName(TitleSide side)
        => side is RankSide rank ? rank.RawName : "";
}
