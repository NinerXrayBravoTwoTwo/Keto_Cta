using Keto_Cta;

namespace DataMiner.TitleGrammar;

/// <summary>
/// Evaluation helpers called from compiled titles. Variable reads bake array
/// slots at compile time; these helpers remain for tests and set membership.
/// </summary>
public static class TitleRuntime
{
    public static double ReadVariable(Subject subject, string name, int visit)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return subject.Get(name, visit);
    }

    public static double ReadSlot(Subject subject, int slot)
    {
        ArgumentNullException.ThrowIfNull(subject);
        if (slot < 0 || slot >= subject.Values.Length)
            return double.NaN;
        return subject.Values[slot];
    }

    public static double ReadSetSlot(Subject subject, string setName, int slot)
    {
        if (!IsMember(subject, setName))
            return double.NaN;
        return ReadSlot(subject, slot);
    }

    public static bool IsMember(Subject subject, string setName)
    {
        var name = setName.EndsWith("-cac", StringComparison.OrdinalIgnoreCase)
            ? setName[..^4]
            : setName;

        return name.ToLowerInvariant() switch
        {
            "omega" => SetRules.IsOmega(subject),
            "alpha" => SetRules.IsAlpha(subject),
            "beta" => SetRules.IsBeta(subject),
            "zeta" => SetRules.IsZeta(subject),
            "gamma" => SetRules.IsGamma(subject),
            "eta" => SetRules.IsEta(subject),
            "theta" => SetRules.IsTheta(subject),
            "betauzeta" => SetRules.IsBeta(subject) || SetRules.IsZeta(subject),
            _ => false
        };
    }

    /// <summary>
    /// Legacy division, semantics version 1: a zero numerator or denominator
    /// gives 0. A zero numerator wins even when the denominator is NaN, matching
    /// CreateSelector.
    /// </summary>
    public static double Divide(double numerator, double denominator)
    {
        if (numerator == 0)
            return 0;
        return denominator == 0 ? 0 : numerator / denominator;
    }

    public static double Td(double value1, double value2, double interval)
    {
        var (td, isInfinite) = MathUtils.Td(value1, value2, interval);
        return isInfinite ? double.PositiveInfinity : td;
    }

    /// <summary>
    /// Td numeric component before the infinite flag is turned into +Infinity.
    /// Old LnTd properties stored Ln of this value, which is 0 when Td is infinite.
    /// </summary>
    public static double TdRaw(double value1, double value2, double interval)
        => MathUtils.Td(value1, value2, interval).Td;

    public static double Predict(double value1, double value2, double interval, double years)
    {
        var td = MathUtils.Td(value1, value2, interval);
        return MathUtils.DblPredict(td, value2, years);
    }

    public static double Min(double left, double right) => Math.Min(left, right);

    public static double Max(double left, double right) => Math.Max(left, right);
}
