using Keto_Cta;

namespace DataMiner.TitleGrammar;

/// <summary>
/// Evaluation helpers called from compiled titles. Phase 3 still reads
/// <see cref="Element"/> and <see cref="Visit"/>; the raw-only subject record
/// is phase 4.
/// </summary>
public static class TitleRuntime
{
    public static double ReadVariable(Element element, string name, int visit)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (visit < 0 || visit >= element.Visits.Count)
            return double.NaN;

        var row = element.Visits[visit];
        return name switch
        {
            "Tps" => row.Tps,
            "Cac" => row.Cac,
            "Ncpv" => row.Ncpv,
            "Tcpv" => row.Tcpv,
            "Pav" => row.Pav,
            "Qangio" => row.Qangio,
            "Heartflow" => row.Heartflow,
            "Years" => row.Years,
            _ => double.NaN
        };
    }

    public static double ReadSetVariable(Element element, string setName, string measure, int visit)
    {
        if (!IsMember(element, setName))
            return double.NaN;
        return ReadVariable(element, measure, visit);
    }

    public static bool IsMember(Element element, string setName)
    {
        var name = setName.EndsWith("-cac", StringComparison.OrdinalIgnoreCase)
            ? setName[..^4]
            : setName;

        return name.ToLowerInvariant() switch
        {
            "omega" => true,
            "alpha" => SetRules.IsAlpha(element),
            "beta" => SetRules.IsBeta(element),
            "zeta" => SetRules.IsZeta(element),
            "gamma" => SetRules.IsGamma(element),
            "eta" => SetRules.IsEta(element),
            "theta" => SetRules.IsTheta(element),
            "betauzeta" => SetRules.IsBeta(element) || SetRules.IsZeta(element),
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
