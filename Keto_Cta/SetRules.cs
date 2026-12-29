namespace Keto_Cta;

// <summary>
//     The leaf sets of the Keto CTA data set in this subset partition
//     set definitions
// 
//       isZeta = v2.Tps < v1.Tps
//            or v2.Cac < v1.Cac;
//
// Definitions based on the provided sets and conditions:
//     • Ω : Omega, All active participants (loaded rows except Ignore)
//     ◦ 99 participants
//     • α : Alpha, { x ∈ Ω | ¬isZeta(x) }
//     ◦ 89 participants (CAC and TPS stable or increasing)
//     • ζ : Zeta, { x ∈ Ω | isZeta(x) }
//     ◦ 10 participants (CAC or TPS decrease)
//     • β : Beta, { x ∈ α | cac1(x) ≠ 0 ∨ cac2(x) ≠ 0 }
//     ◦ 40 participants (non-zero CAC in α)
//     • γ : Gamma, { x ∈ α | cac1(x) = 0 ∧ cac2(x) = 0 }
//     ◦ 49 participants (zero CAC in α)
//     • η : Eta, { x ∈ β | Δcac(x) &gt; 10 }
//     ◦ 17 participants (larger CAC increase)
//     • θ : Theta, { x ∈ β | Δcac(x) ≤ 10 }
//     ◦ 23 participants (smaller CAC increase)
//     • Ignore : clerical-error rows kept in the CSV so later row-based Ids stay intact
//     ◦ 1 participant (1-based data row 89)
// </summary>
public enum LeafSetName
{
    Ignore = 0, // Clerical-error row excluded from every analysis set
    Zeta = 1, // Plaque regression
    Gamma = 2, // Zero CAC
    Theta = 3, // Smaller CAC increase  
    Eta = 4 // Larger CAC increase
}

public enum SetName
{
    Omega = 0, // All participants, Zeta U Gamma U Theta U Eta
    Alpha = 5, // Non-Zeta participants
    Beta = 6, // Non-Zeta with non-zero CAC, Alpha Except Beta
    Zeta = 1, // Plaque regression
    Gamma = 2, // Zero CAC in Alpha, Alpha exclude Gamma
    Theta = 3, // Smaller CAC increase in Beta
    Eta = 4, // Larger CAC increase in Beta
    BetaUZeta = 7,  // Beta union Zeta Eta and Theta are closely related to the Zeta set in terms of CAC
}

// <summary>
//     “Element”
//     It depersonalizes the data, avoids implying transactional state,
//     and aligns with the mathematical framework of your subset partition.
//     The updated code reflects this change while maintaining the same
//     functionality, ensuring clarity and precision in your terminology.
//     I think this will make your project easier to reason about as it grows.
//     It also avoids the potential confusion of using a term like "Participant" when the
//     data does not actually contain personal information.
// </summary>
public static class SetRules
{
    /// <summary>
    /// 1-based CSV data-row numbers that stay in the file so later
    /// <see cref="Subject.Id"/> values do not shift, but are classified as
    /// <see cref="LeafSetName.Ignore"/> and kept out of every analysis set.
    /// DatasetLoader numbers the first data row as 1, matching Subject.Id.
    /// </summary>
    public static readonly int[] IgnoredDataRows = [89];

    public static bool IsIgnoredDataRow(int dataRowNumber) =>
        Array.IndexOf(IgnoredDataRows, dataRowNumber) >= 0;

    public static LeafSetName ComputeSetState(Subject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        if (subject.MemberSet == LeafSetName.Ignore)
            return LeafSetName.Ignore;

        return ComputeSetState(
            subject.Get("Tps", 0),
            subject.Get("Cac", 0),
            subject.Get("Tps", 1),
            subject.Get("Cac", 1));
    }

    /// <summary>
    /// Same leaf rule as before: Zeta if TPS or CAC fell, else Gamma if both CAC
    /// values are 0, else Eta or Theta by the CAC change over 10. Visit indexes
    /// 0 and 1 are the study's visit 1 and visit 2.
    /// </summary>
    public static LeafSetName ComputeSetState(double v1Tps, double v1Cac, double v2Tps, double v2Cac)
    {
        if (v2Tps < v1Tps || v2Cac < v1Cac)
            return LeafSetName.Zeta; // Plaque regression

        if (v1Cac == 0 && v2Cac == 0) return LeafSetName.Gamma; // Zero CAC

        return (v2Cac - v1Cac) switch // Delta CAC
        {
            > 10 => LeafSetName.Eta,
            <= 10 => LeafSetName.Theta,
            _ => throw new NotImplementedException()
        };
    }

    public static bool IsBeta(Subject subject) => IsAlpha(subject) && (subject.Get("Cac", 0) != 0 || subject.Get("Cac", 1) != 0);
    public static bool IsAlpha(Subject subject) =>
        subject.MemberSet is LeafSetName.Gamma or LeafSetName.Theta or LeafSetName.Eta;

    public static bool IsZeta(Subject subject) => subject.MemberSet == LeafSetName.Zeta;
    public static bool IsGamma(Subject subject) => subject.MemberSet == LeafSetName.Gamma;
    public static bool IsTheta(Subject subject) => subject.MemberSet == LeafSetName.Theta; // Smaller CAC increase
    public static bool IsEta(Subject subject) => subject.MemberSet == LeafSetName.Eta; // Larger CAC increase
    public static bool IsIgnore(Subject subject) => subject.MemberSet == LeafSetName.Ignore;
    public static bool IsOmega(Subject subject) =>
        subject.MemberSet is LeafSetName.Zeta or LeafSetName.Gamma or LeafSetName.Theta or LeafSetName.Eta;

    /// <summary>
    /// Analysis sets emitted for one title, in the historical GoldDust order.
    /// <see cref="SetName"/> numeric order is Omega, Zeta, Gamma, Theta, Eta,
    /// Alpha, Beta, BetaUZeta, which is not the emission order. Ignore is a
    /// leaf, not a <see cref="SetName"/>, and is never listed here.
    /// </summary>
    public static readonly SetName[] AnalysisSets =
    [
        SetName.Omega,
        SetName.Alpha,
        SetName.Zeta,
        SetName.Beta,
        SetName.Gamma,
        SetName.Theta,
        SetName.Eta,
        SetName.BetaUZeta,
    ];

    public static Subject[] Members(SetName setName, IEnumerable<Subject> subjects) => setName switch
    {
        SetName.Omega => subjects.Where(e => e.MemberSet is LeafSetName.Zeta or LeafSetName.Gamma or LeafSetName.Theta or LeafSetName.Eta).ToArray(),
        SetName.Alpha => subjects.Where(e => e.MemberSet is LeafSetName.Theta or LeafSetName.Eta or LeafSetName.Gamma).ToArray(),
        SetName.Beta => subjects.Where(e => e.MemberSet is LeafSetName.Theta or LeafSetName.Eta).ToArray(),
        SetName.Zeta => subjects.Where(e => e.MemberSet == LeafSetName.Zeta).ToArray(),
        SetName.Gamma => subjects.Where(e => e.MemberSet == LeafSetName.Gamma).ToArray(),
        SetName.Theta => subjects.Where(e => e.MemberSet == LeafSetName.Theta).ToArray(),
        SetName.Eta => subjects.Where(e => e.MemberSet == LeafSetName.Eta).ToArray(),
        SetName.BetaUZeta => subjects.Where(e => e.MemberSet is LeafSetName.Theta or LeafSetName.Eta or LeafSetName.Zeta).ToArray(),
        _ => throw new ArgumentOutOfRangeException(nameof(setName), setName, null)
    };
}
