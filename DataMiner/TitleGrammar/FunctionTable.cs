namespace DataMiner.TitleGrammar;

public enum FunctionArityKind
{
    Fixed,
    Variadic
}

public sealed record FunctionSpec(
    string Name,
    FunctionArityKind ArityKind,
    int MinArity,
    int? MaxArity)
{
    public bool Accepts(int count)
        => count >= MinArity && (MaxArity is null || count <= MaxArity);
}

/// <summary>
/// Decided title functions. No optional arguments and no defaults.
/// </summary>
public static class FunctionTable
{
    public static readonly FunctionSpec Ln = new("Ln", FunctionArityKind.Fixed, 1, 1);
    public static readonly FunctionSpec Min = new("Min", FunctionArityKind.Variadic, 2, null);
    public static readonly FunctionSpec Max = new("Max", FunctionArityKind.Variadic, 2, null);
    public static readonly FunctionSpec Td = new("Td", FunctionArityKind.Fixed, 3, 3);
    public static readonly FunctionSpec Predict = new("Predict", FunctionArityKind.Fixed, 4, 4);

    public static readonly IReadOnlyList<FunctionSpec> All = [Ln, Min, Max, Td, Predict];

    private static readonly Dictionary<string, FunctionSpec> ByName =
        All.ToDictionary(spec => spec.Name, StringComparer.OrdinalIgnoreCase);

    public static FunctionSpec? Find(string name)
        => ByName.TryGetValue(name, out var spec) ? spec : null;

    public static IReadOnlyList<string> Names { get; } = All.Select(spec => spec.Name).ToArray();
}
