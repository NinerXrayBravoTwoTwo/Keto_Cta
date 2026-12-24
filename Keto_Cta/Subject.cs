namespace Keto_Cta;

/// <summary>
/// One study participant. Holds only raw measured values: an Id, a double[]
/// whose slots come from the CSV header through the data dictionary, a Years
/// value per visit relative to visit 0, and the leaf set assigned by SetRules.
/// Visit dates are never stored. Derived values such as Ln, deltas, Td and
/// Predict are title expressions, not stored properties.
/// </summary>
public sealed class Subject
{
    public Subject(string id, int visitCount, double[] values, LeafSetName memberSet)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(values);
        if (visitCount < 1)
            throw new ArgumentOutOfRangeException(nameof(visitCount), visitCount, "A subject needs at least one visit.");
        if (values.Length != visitCount * SlotMap.Current.VariableCount)
            throw new ArgumentException(
                $"Raw-value array length {values.Length} does not match {visitCount} visits and {SlotMap.Current.VariableCount} variables.",
                nameof(values));

        Id = id;
        VisitCount = visitCount;
        Values = values;
        MemberSet = memberSet;
    }

    /// <summary>
    /// The synthetic identifier for the subject, based on data row number, not a
    /// personal identifier in the study data.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Number of visits held in <see cref="Values"/>. Index 0 is CSV prefix V1_
    /// (Jill's visit 1, titles' visit 0).
    /// </summary>
    public int VisitCount { get; }

    /// <summary>
    /// Raw measured values. Missing cells are NaN, never 0. Compiled titles read
    /// these slots by index.
    /// </summary>
    public double[] Values { get; }

    /// <summary>
    /// Leaf set on the visit 0 to 1 transition, assigned by <see cref="SetRules"/>.
    /// </summary>
    public LeafSetName MemberSet { get; }

    public double Get(string name, int visit)
    {
        if (visit < 0 || visit >= VisitCount)
            return double.NaN;

        var slot = SlotMap.Current.Slot(name, visit);
        return slot < Values.Length ? Values[slot] : double.NaN;
    }

    public void Set(string name, int visit, double value)
    {
        if (visit < 0 || visit >= VisitCount)
            throw new ArgumentOutOfRangeException(nameof(visit), visit, "Visit index is outside this subject.");
        Values[SlotMap.Current.Slot(name, visit)] = value;
    }

    /// <summary>
    /// Years from the first visit to this visit. Missing when the interval is unknown.
    /// </summary>
    public double Years(int visit) => Get("Years", visit);

    public bool IsBeta => SetRules.IsBeta(this);
    public bool IsAlpha => SetRules.IsAlpha(this);
    public bool IsZeta => SetRules.IsZeta(this);
    public bool IsGamma => SetRules.IsGamma(this);
    public bool IsTheta => SetRules.IsTheta(this);
    public bool IsEta => SetRules.IsEta(this);
    public bool IsIgnore => SetRules.IsIgnore(this);

    public override string ToString()
    {
        var visits = new string[VisitCount];
        for (var visit = 0; visit < VisitCount; visit++)
        {
            visits[visit] =
                $"V{visit + 1}: Tps {Get("Tps", visit):F3}, Cac {Get("Cac", visit):F3}, " +
                $"Ncpv {Get("Ncpv", visit):F3}, Tcpv {Get("Tcpv", visit):F3}, Pav {Get("Pav", visit):F3}, " +
                $"QAngio {Get("Qangio", visit):F3}, Years {Years(visit):F3}";
        }

        return $"Id: {Id} {MemberSet}" + Environment.NewLine + string.Join(Environment.NewLine, visits);
    }

    /// <summary>
    /// Builds a subject from a filled raw-value array and assigns leaf membership
    /// from visits 0 and 1. Today's set division needs that pair.
    /// </summary>
    public static Subject Create(string id, int visitCount, double[] values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(values);
        if (visitCount < 2)
            throw new ArgumentException(
                "Today's set division is defined on visits 0 and 1, so a subject needs both visits.",
                nameof(visitCount));

        var memberSet = SetRules.ComputeSetState(
            Read(values, visitCount, "Tps", 0),
            Read(values, visitCount, "Cac", 0),
            Read(values, visitCount, "Tps", 1),
            Read(values, visitCount, "Cac", 1));
        return new Subject(id, visitCount, values, memberSet);
    }

    private static double Read(double[] values, int visitCount, string name, int visit)
    {
        if (visit < 0 || visit >= visitCount)
            return double.NaN;
        var slot = SlotMap.Current.Slot(name, visit);
        return slot < values.Length ? values[slot] : double.NaN;
    }
}
