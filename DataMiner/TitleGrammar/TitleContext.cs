using Keto_Cta;

namespace DataMiner.TitleGrammar;

/// <summary>
/// Names and visit count used when resolving a title. The current study has
/// visits 0 and 1. Years is a dictionary variable, so Years0 and Years1 resolve.
/// </summary>
public sealed class TitleContext
{
    public TitleContext(
        IReadOnlyList<string> variableNames,
        int visitCount,
        IReadOnlyList<string>? setNames = null)
    {
        ArgumentNullException.ThrowIfNull(variableNames);
        if (visitCount < 1)
            throw new ArgumentOutOfRangeException(nameof(visitCount));

        VariableNames = variableNames;
        VisitCount = visitCount;
        SetNames = setNames ?? DefaultSetNames;
        VariableLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in variableNames)
            VariableLookup[name] = name;
        SetLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in SetNames)
            SetLookup[name] = name;
    }

    public static readonly string[] DefaultSetNames =
    [
        "Omega", "Alpha", "Beta", "Zeta", "Gamma", "Eta", "Theta", "BetaUZeta",
        "Zeta-cac", "Alpha-cac", "Beta-cac", "Gamma-cac", "Eta-cac", "Theta-cac"
    ];

    public static TitleContext CurrentStudy { get; } = new(
        DataDictionary.Current.Variables.Select(variable => variable.Name).ToArray(),
        visitCount: 2);

    public IReadOnlyList<string> VariableNames { get; }

    public int VisitCount { get; }

    public IReadOnlyList<string> SetNames { get; }

    internal Dictionary<string, string> VariableLookup { get; }

    internal Dictionary<string, string> SetLookup { get; }

    public IEnumerable<string> VisitVariables()
    {
        foreach (var name in VariableNames)
        {
            for (var visit = 0; visit < VisitCount; visit++)
                yield return name + visit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
