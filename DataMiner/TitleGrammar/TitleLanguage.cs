namespace DataMiner.TitleGrammar;

/// <summary>
/// Public entry point for the explicit title grammar. Branch title-grammar-parser
/// builds this parser; it is not wired into CreateSelector.
/// </summary>
public static class TitleLanguage
{
    public static ParsedTitle Parse(string title, TitleContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        context ??= TitleContext.CurrentStudy;

        var parser = new TitleParser(title);
        var (dependent, regressor, modifiers) = parser.ParseTitle();
        dependent = TitleResolver.Resolve(dependent, context);
        regressor = TitleResolver.Resolve(regressor, context);
        var fit = FitModifiers.Resolve(modifiers, dependent, regressor);

        var canonicalDependent = CanonicalPrinter.PrintSide(dependent);
        var canonicalRegressor = CanonicalPrinter.PrintSide(regressor);
        var canonicalBase = canonicalDependent + " vs. " + canonicalRegressor;
        var suffix = FitModifiers.CanonicalSuffix(fit);
        var canonicalTitle = canonicalBase + suffix;
        return new ParsedTitle
        {
            Source = title,
            Dependent = dependent,
            Regressor = regressor,
            CanonicalDependent = canonicalDependent,
            CanonicalRegressor = canonicalRegressor,
            CanonicalBaseTitle = canonicalBase,
            CanonicalTitle = canonicalTitle,
            TitleId = TitleId.Compute(canonicalDependent, canonicalRegressor, suffix),
            BaseTitleId = TitleId.Compute(canonicalDependent, canonicalRegressor),
            Fit = new FitSpec(fit)
        };
    }

    public static string Canonical(string title, TitleContext? context = null)
        => Parse(title, context).CanonicalTitle;

    public static bool TryParse(string title, out ParsedTitle? parsed, out ParseError? error, TitleContext? context = null)
    {
        try
        {
            parsed = Parse(title, context);
            error = null;
            return true;
        }
        catch (ParseError ex)
        {
            parsed = null;
            error = ex;
            return false;
        }
    }
}
