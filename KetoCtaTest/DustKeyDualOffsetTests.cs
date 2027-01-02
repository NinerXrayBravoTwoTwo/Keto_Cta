using DataMiner;
using Keto_Cta;

namespace KetoCtaTest;

/// <summary>
/// Dual-offset titles hash their canonical form. Equal offsets fold to +a;
/// unequal pairs are distinct from that shared offset and from each other.
/// </summary>
[Trait("Category", "Integration")]
public class DustKeyDualOffsetTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Theory]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +x10 +y10")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +10:10")]
    public void EqualDualOffsetsShareTheFoldedKey(string spelled)
    {
        var miner = new GoldMiner(Quant, Qangio);
        var folded = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=power +10");
        var dual = miner.AuDust(SetName.Omega, spelled);

        Assert.NotNull(folded);
        Assert.NotNull(dual);
        Assert.Equal(folded!.Key, dual!.Key);
    }

    [Fact]
    public void UnequalOffsetsHashDifferentlyFromEqualOnesAndFromEachOther()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var equal = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=power +10");
        var unequal = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=power +x10 +y100");
        var swapped = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=power +x100 +y10");
        var pair = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=power +10:100");

        Assert.NotNull(equal);
        Assert.NotNull(unequal);
        Assert.NotNull(swapped);
        Assert.NotNull(pair);
        Assert.NotEqual(equal!.Key, unequal!.Key);
        Assert.NotEqual(unequal.Key, swapped!.Key);
        Assert.Equal(unequal.Key, pair!.Key);
    }
}
