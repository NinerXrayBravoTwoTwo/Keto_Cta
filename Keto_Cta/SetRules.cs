namespace Keto_Cta;

// <summary>
//     The four current leaf sets of the Keto CTA data set in this subset partition
//     set definitions
// 
//       isZeta = v2.Tps < v1.Tps
//            or v2.Cac < v1.Cac;
//
// Definitions based on the provided sets and conditions:
//     • Ω : Omega, All participants
//     ◦ 100 participants
//     • α : Alpha, { x ∈ Ω | ¬isZeta(x) }
//     ◦ 89 participants (CAC and TPS stable or increasing)
//     • ζ : Zeta, { x ∈ Ω | isZeta(x) }
//     ◦ 11 participants (CAC or TPS decrease)
//     • β : Beta, { x ∈ α | cac1(x) ≠ 0 ∨ cac2(x) ≠ 0 }
//     ◦ 40 participants (non-zero CAC in α)
//     • γ : Gamma, { x ∈ α | cac1(x) = 0 ∧ cac2(x) = 0 }
//     ◦ 49 participants (zero CAC in α)
//     • η : Eta, { x ∈ β | Δcac(x) &gt; 10 }
//     ◦ 17 participants (larger CAC increase)
//     • θ : Theta, { x ∈ β | Δcac(x) ≤ 10 }
//     ◦ 23 participants (smaller CAC increase)
// </summary>
[Serializable]
public enum LeafSetName
{
    Zeta = 1, // Plaque regression
    Gamma = 2, // Zero CAC
    Theta = 3, // Smaller CAC increase  
    Eta = 4 // Larger CAC increase
}

[Serializable]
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
    public static LeafSetName ComputeSetState(Visit v1, Visit v2)
    {
        if (v2.Tps < v1.Tps || v2.Cac < v1.Cac)
            return LeafSetName.Zeta; // Plaque regression

        if (v1.Cac == 0 && v2.Cac == 0) return LeafSetName.Gamma; // Zero CAC

        return (v2.Cac - v1.Cac) switch // Delta CAC
        {
            > 10 => LeafSetName.Eta,
            <= 10 => LeafSetName.Theta,
            _ => throw new NotImplementedException()
        };
    }

    public static bool IsBeta(Element element) => IsAlpha(element) && (element.Visits[0].Cac != 0 || element.Visits[1].Cac != 0);
    public static bool IsAlpha(Element element) => element.MemberSet != LeafSetName.Zeta; // Not Plaque regression

    public static bool IsZeta(Element element) => element.MemberSet == LeafSetName.Zeta;
    public static bool IsGamma(Element element) => element.MemberSet == LeafSetName.Gamma;
    public static bool IsTheta(Element element) => element.MemberSet == LeafSetName.Theta; // Smaller CAC increase
    public static bool IsEta(Element element) => element.MemberSet == LeafSetName.Eta; // Larger CAC increase

    public static Element[] Members(SetName setName, IEnumerable<Element> elements) => setName switch
    {
        SetName.Omega => elements.Where(e => e.MemberSet is LeafSetName.Zeta or LeafSetName.Gamma or LeafSetName.Theta or LeafSetName.Eta).ToArray(),
        SetName.Alpha => elements.Where(e => e.MemberSet is LeafSetName.Theta or LeafSetName.Eta or LeafSetName.Gamma).ToArray(),
        SetName.Beta => elements.Where(e => e.MemberSet is LeafSetName.Theta or LeafSetName.Eta).ToArray(),
        SetName.Zeta => elements.Where(e => e.MemberSet == LeafSetName.Zeta).ToArray(),
        SetName.Gamma => elements.Where(e => e.MemberSet == LeafSetName.Gamma).ToArray(),
        SetName.Theta => elements.Where(e => e.MemberSet == LeafSetName.Theta).ToArray(),
        SetName.Eta => elements.Where(e => e.MemberSet == LeafSetName.Eta).ToArray(),
        SetName.BetaUZeta => elements.Where(e => e.MemberSet is LeafSetName.Theta or LeafSetName.Eta or LeafSetName.Zeta).ToArray(),
        _ => throw new ArgumentOutOfRangeException(nameof(setName), setName, null)
    };
}
