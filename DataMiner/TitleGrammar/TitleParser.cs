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

        var offsetForm = OffsetForm.None;
        double? offsetX = null;
        double? offsetY = null;
        var unsigned = false;
        var offsetColumn = 0;
        var offsetYColumn = 0;
        string? offsetToken = null;
        string? offsetYToken = null;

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
            var first = ReadOffsetClause(plus);
            offsetForm = first.Form;
            offsetX = first.OffsetX;
            offsetY = first.OffsetY;
            offsetToken = first.Token;
            offsetYColumn = first.OffsetYColumn;
            offsetYToken = first.OffsetYToken;

            if (_current.Kind == TokenKind.Plus)
            {
                if (first.Form != OffsetForm.AxisX)
                {
                    throw new ParseError(
                        first.Form == OffsetForm.AxisY
                            ? "axis offsets are written in x-then-y order, for example +x10 +y100"
                            : "offset '+a' is given twice",
                        _current.Column,
                        _current.Text);
                }

                var secondPlus = _current;
                Advance();
                var second = ReadOffsetClause(secondPlus);
                if (second.Form != OffsetForm.AxisY)
                {
                    throw new ParseError(
                        "axis offsets are written in x-then-y order, for example +x10 +y100",
                        secondPlus.Column,
                        second.Token ?? secondPlus.Text);
                }

                offsetForm = OffsetForm.AxisXY;
                offsetY = second.OffsetY;
                offsetYColumn = secondPlus.Column;
                offsetYToken = second.Token;
            }
        }

        if (_current.Kind == TokenKind.Plus)
            throw new ParseError("offset '+a' is given twice", _current.Column, _current.Text);

        if (_current.Kind == TokenKind.Identifier &&
            _current.Text.Equals("unsigned", StringComparison.OrdinalIgnoreCase))
        {
            if (offsetForm == OffsetForm.None)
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
            OffsetForm = offsetForm,
            OffsetX = offsetX,
            OffsetY = offsetY,
            Unsigned = unsigned,
            OffsetColumn = offsetColumn,
            OffsetYColumn = offsetYColumn,
            OffsetToken = offsetToken,
            OffsetYToken = offsetYToken
        };
    }

    private OffsetClause ReadOffsetClause(LexToken plus)
    {
        if (_current.Kind == TokenKind.End)
        {
            throw new ParseError(
                "expected a finite number after '+', for example +0.5",
                plus.Column,
                plus.Text);
        }

        if (_current.LeadingBlank)
        {
            throw new ParseError(
                "write the offset with '+' directly before the number, for example +0.5",
                plus.Column,
                plus.Text);
        }

        var start = _current.Column - 1;
        var source = _lexer.Source;
        if (start >= 0 && start < source.Length && IsAxisLetter(source[start]))
            return ReadAxisOffset(plus, start);

        var value = ReadOffsetValue(plus);
        var token = "+" + FitToken(value);
        if (_current.Kind != TokenKind.Colon)
            return new OffsetClause(OffsetForm.Shared, value, value, token, 0, null);

        var colon = _current;
        if (colon.LeadingBlank)
        {
            throw new ParseError(
                "write the pair offset as +a:b, for example +10:100",
                colon.Column,
                colon.Text);
        }

        Advance();
        if (_current.Kind == TokenKind.End || _current.LeadingBlank)
        {
            throw new ParseError(
                "write the pair offset as +a:b, for example +10:100",
                colon.Column,
                colon.Text);
        }

        var second = ReadOffsetValue(colon);
        return new OffsetClause(
            OffsetForm.Pair,
            value,
            second,
            "+" + FitToken(value) + ":" + FitToken(second),
            colon.Column,
            FitToken(second));
    }

    private OffsetClause ReadAxisOffset(LexToken plus, int start)
    {
        var source = _lexer.Source;
        var axis = char.ToLowerInvariant(source[start]);
        var index = start + 1;
        if (index < source.Length && char.IsWhiteSpace(source[index]))
        {
            throw new ParseError(
                "write the axis offset with the letter directly before the number, for example +x10",
                plus.Column,
                plus.Text);
        }

        var (value, lexeme, next) = ReadOffsetNumberFromSource(source, index, plus);
        Resync(next);
        var token = "+" + axis + lexeme;
        return axis == 'x'
            ? new OffsetClause(OffsetForm.AxisX, value, null, token, 0, null)
            : new OffsetClause(OffsetForm.AxisY, null, value, token, plus.Column, token);
    }

    private (double Value, string Lexeme, int Next) ReadOffsetNumberFromSource(string source, int start, LexToken plus)
    {
        if (start >= source.Length)
        {
            throw new ParseError(
                "expected a finite number after '+', for example +0.5",
                plus.Column,
                plus.Text);
        }

        if (source[start] == '-')
        {
            throw new ParseError(
                "a must not be negative",
                start + 1,
                "-");
        }

        if (MatchWord(source, start, "NaN") || MatchWord(source, start, "Infinity"))
        {
            var word = MatchWord(source, start, "NaN") ? "NaN" : "Infinity";
            throw new ParseError("a must be finite", start + 1, word);
        }

        var index = start;
        if (source[index] == '.')
        {
            index++;
            if (index >= source.Length || !char.IsDigit(source[index]))
            {
                throw new ParseError(
                    "expected a finite number after '+', for example +0.5",
                    start + 1,
                    source[start].ToString());
            }

            while (index < source.Length && char.IsDigit(source[index]))
                index++;
        }
        else if (char.IsDigit(source[index]))
        {
            while (index < source.Length && char.IsDigit(source[index]))
                index++;
            if (index < source.Length && source[index] == '.')
            {
                index++;
                while (index < source.Length && char.IsDigit(source[index]))
                    index++;
            }
        }
        else
        {
            throw new ParseError(
                "expected a finite number after '+', for example +0.5",
                start + 1,
                source[start].ToString());
        }

        if (index < source.Length && (source[index] == 'e' || source[index] == 'E'))
        {
            var expStart = index;
            index++;
            if (index < source.Length && (source[index] == '+' || source[index] == '-'))
                index++;
            if (index >= source.Length || !char.IsDigit(source[index]))
            {
                throw new ParseError(
                    "exponent needs at least one digit",
                    expStart + 1,
                    source[expStart..Math.Min(index, source.Length)]);
            }

            while (index < source.Length && char.IsDigit(source[index]))
                index++;
        }

        var lexeme = source[start..index];
        if (!double.TryParse(lexeme, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) ||
            !double.IsFinite(value))
        {
            throw new ParseError("a must be finite", start + 1, lexeme);
        }

        return (value, lexeme, index);
    }

    private void Resync(int index)
    {
        _lexer.Index = index;
        _current = _lexer.Next();
    }

    private static bool IsAxisLetter(char c) => c is 'x' or 'X' or 'y' or 'Y';

    private static bool MatchWord(string source, int start, string word)
    {
        if (start + word.Length > source.Length)
            return false;
        if (!source.AsSpan(start, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase))
            return false;
        var after = start + word.Length;
        return after >= source.Length || !char.IsLetterOrDigit(source[after]);
    }

    private static string FitToken(double value)
        => (value == 0 ? 0.0 : value).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private readonly record struct OffsetClause(
        OffsetForm Form,
        double? OffsetX,
        double? OffsetY,
        string Token,
        int OffsetYColumn,
        string? OffsetYToken);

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
