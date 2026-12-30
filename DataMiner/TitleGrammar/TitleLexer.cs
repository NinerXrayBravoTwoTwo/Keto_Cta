using System.Globalization;

namespace DataMiner.TitleGrammar;

internal enum TokenKind
{
    End,
    Identifier,
    Number,
    Plus,
    Minus,
    Star,
    Slash,
    Caret,
    LParen,
    RParen,
    Comma,
    Dot,
    LBracket,
    RBracket,
    Pipe,
    Equals,
    Colon
}

internal readonly record struct LexToken(
    TokenKind Kind,
    string Text,
    int Column,
    bool LeadingBlank,
    double Number = 0);

internal sealed class TitleLexer
{
    private readonly string _source;
    private int _index;

    public TitleLexer(string source)
    {
        _source = source ?? "";
    }

    public string Source => _source;

    public int Index
    {
        get => _index;
        set => _index = value;
    }

    public LexToken Next()
    {
        var leadingBlank = SkipBlanks();
        if (_index >= _source.Length)
            return new LexToken(TokenKind.End, "", _index + 1, leadingBlank);

        var start = _index;
        var c = _source[_index];

        if (char.IsLetter(c))
            return ReadIdentifier(start, leadingBlank);

        if (char.IsDigit(c) || (c == '.' && _index + 1 < _source.Length && char.IsDigit(_source[_index + 1])))
            return ReadNumber(start, leadingBlank);

        _index++;
        return c switch
        {
            '+' => new LexToken(TokenKind.Plus, "+", start + 1, leadingBlank),
            '-' => new LexToken(TokenKind.Minus, "-", start + 1, leadingBlank),
            '*' => new LexToken(TokenKind.Star, "*", start + 1, leadingBlank),
            '/' => new LexToken(TokenKind.Slash, "/", start + 1, leadingBlank),
            '^' => new LexToken(TokenKind.Caret, "^", start + 1, leadingBlank),
            '(' => new LexToken(TokenKind.LParen, "(", start + 1, leadingBlank),
            ')' => new LexToken(TokenKind.RParen, ")", start + 1, leadingBlank),
            ',' => new LexToken(TokenKind.Comma, ",", start + 1, leadingBlank),
            '.' => new LexToken(TokenKind.Dot, ".", start + 1, leadingBlank),
            '[' => new LexToken(TokenKind.LBracket, "[", start + 1, leadingBlank),
            ']' => new LexToken(TokenKind.RBracket, "]", start + 1, leadingBlank),
            '|' => new LexToken(TokenKind.Pipe, "|", start + 1, leadingBlank),
            '=' => new LexToken(TokenKind.Equals, "=", start + 1, leadingBlank),
            ':' => new LexToken(TokenKind.Colon, ":", start + 1, leadingBlank),
            _ => throw new ParseError($"unexpected character '{c}'", start + 1, c.ToString())
        };
    }

    private bool SkipBlanks()
    {
        var start = _index;
        while (_index < _source.Length && char.IsWhiteSpace(_source[_index]))
            _index++;
        return _index > start;
    }

    private LexToken ReadIdentifier(int start, bool leadingBlank)
    {
        _index++;
        while (_index < _source.Length && char.IsLetterOrDigit(_source[_index]))
            _index++;

        if (_index < _source.Length && char.IsWhiteSpace(_source[_index]))
        {
            var after = _index;
            while (after < _source.Length && char.IsWhiteSpace(_source[after]))
                after++;
            if (after < _source.Length && char.IsDigit(_source[after]))
            {
                throw new ParseError(
                    "a blank inside an identifier is an error",
                    start + 1,
                    _source[start.._index]);
            }
        }

        return new LexToken(TokenKind.Identifier, _source[start.._index], start + 1, leadingBlank);
    }

    private LexToken ReadNumber(int start, bool leadingBlank)
    {
        if (_source[_index] == '.')
        {
            _index++;
            ReadDigits();
        }
        else
        {
            ReadDigits();
            if (_index < _source.Length && _source[_index] == '.')
            {
                _index++;
                if (_index < _source.Length && char.IsDigit(_source[_index]))
                    ReadDigits();
            }
        }

        if (_index < _source.Length && (_source[_index] == 'e' || _source[_index] == 'E'))
        {
            var expStart = _index;
            _index++;
            if (_index < _source.Length && (_source[_index] == '+' || _source[_index] == '-'))
                _index++;
            if (_index >= _source.Length || !char.IsDigit(_source[_index]))
            {
                throw new ParseError(
                    "exponent needs at least one digit",
                    expStart + 1,
                    _source[expStart..Math.Min(_index, _source.Length)]);
            }

            ReadDigits();
        }

        var lexeme = _source[start.._index];
        if (!double.TryParse(lexeme, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            throw new ParseError($"invalid number '{lexeme}'", start + 1, lexeme);

        return new LexToken(TokenKind.Number, lexeme, start + 1, leadingBlank, value);
    }

    private void ReadDigits()
    {
        while (_index < _source.Length && char.IsDigit(_source[_index]))
            _index++;
    }
}

internal static class EditDistance
{
    public static int Distance(string left, string right)
    {
        left ??= "";
        right ??= "";
        var n = left.Length;
        var m = right.Length;
        var prev = new int[m + 1];
        var curr = new int[m + 1];
        for (var j = 0; j <= m; j++)
            prev[j] = j;

        for (var i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= m; j++)
            {
                var cost = char.ToLowerInvariant(left[i - 1]) == char.ToLowerInvariant(right[j - 1]) ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }

    public static IReadOnlyList<string> Nearest(string name, IEnumerable<string> candidates, int take = 3)
    {
        return candidates
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(candidate => (candidate, distance: Distance(name, candidate)))
            .Where(item => item.distance > 0 && item.distance <= Math.Max(2, name.Length / 2 + 1))
            .OrderBy(item => item.distance)
            .ThenBy(item => item.candidate, StringComparer.OrdinalIgnoreCase)
            .Take(take)
            .Select(item => item.candidate)
            .ToArray();
    }
}
