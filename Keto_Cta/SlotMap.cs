namespace Keto_Cta;

/// <summary>
/// Assigns each dictionary variable a slot in a subject's raw-value array.
/// Slot = visitIndex * VariableCount + dictionary index. Years is stored in
/// the same array so compiled titles can read Years0 the same way as Cac0.
/// </summary>
public sealed class SlotMap
{
    private readonly Dictionary<string, int> _indexByName;

    private SlotMap(IReadOnlyList<string> names)
    {
        Names = names;
        VariableCount = names.Count;
        _indexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < names.Count; i++)
            _indexByName[names[i]] = i;
    }

    public static SlotMap Current { get; } = FromDictionary(DataDictionary.Current);

    public IReadOnlyList<string> Names { get; }

    public int VariableCount { get; }

    public static SlotMap FromDictionary(DataDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        return new SlotMap(dictionary.Variables.Select(variable => variable.Name).ToArray());
    }

    public int IndexOf(string name)
    {
        if (!_indexByName.TryGetValue(name, out var index))
            throw new ArgumentOutOfRangeException(nameof(name), name, "Variable is not in the data dictionary.");
        return index;
    }

    public int Slot(string name, int visit)
    {
        if (visit < 0)
            throw new ArgumentOutOfRangeException(nameof(visit), visit, "Visit index must be non-negative.");
        return visit * VariableCount + IndexOf(name);
    }

    public double[] Allocate(int visitCount)
    {
        if (visitCount < 1)
            throw new ArgumentOutOfRangeException(nameof(visitCount), visitCount, "A subject needs at least one visit.");

        var values = new double[visitCount * VariableCount];
        Array.Fill(values, double.NaN);
        return values;
    }
}
