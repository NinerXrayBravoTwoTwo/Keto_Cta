namespace DataMiner.TitleGrammar;

/// <summary>
/// A title parse or name-resolution failure. Derives from
/// <see cref="ArgumentException"/> so existing catch blocks keep working.
/// Column is 1-based.
/// </summary>
public sealed class ParseError : ArgumentException
{
    public ParseError(string message, int column, string token, IReadOnlyList<string>? suggestions = null)
        : base(Format(message, column, token, suggestions))
    {
        Detail = message;
        Column = column;
        Token = token;
        Suggestions = suggestions ?? [];
    }

    /// <summary>The message without the column prefix.</summary>
    public string Detail { get; }

    public int Column { get; }

    public string Token { get; }

    public IReadOnlyList<string> Suggestions { get; }

    private static string Format(string message, int column, string token, IReadOnlyList<string>? suggestions)
    {
        var text = $"column {column}: {message}";
        if (suggestions is { Count: > 0 })
            text += " Did you mean: " + string.Join(", ", suggestions) + "?";
        if (!string.IsNullOrEmpty(token))
            text += $" (token '{token}')";
        return text;
    }
}
