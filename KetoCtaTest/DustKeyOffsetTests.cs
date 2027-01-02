using DataMiner;
using Keto_Cta;

namespace KetoCtaTest;

/// <summary>
/// Offset titles hash their canonical form, so spellings of the same offset are one dust.
/// Titles without an offset keep hashing as typed; DustKeyGoldenTests guards those keys.
/// </summary>
[Trait("Category", "Integration")]
public class DustKeyOffsetTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    [Theory]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=power +0.50", "Ncpv1 vs. Ncpv0 | fit=power +0.5")]
    [InlineData("Ncpv1 vs. Ncpv0 | fit=exp +1 UNSIGNED", "Ncpv1 vs. Ncpv0 | fit=exp +1 unsigned")]
    [InlineData("Ncpv1 vs. Ncpv0|fit=log+1e0", "Ncpv1 vs. Ncpv0 | fit=log +1")]
    public void OffsetSpellingsShareOneKey(string spelled, string canonical)
    {
        var miner = new GoldMiner(Quant, Qangio);
        var a = miner.AuDust(SetName.Omega, spelled);
        var b = miner.AuDust(SetName.Omega, canonical);

        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.Equal(b!.Key, a!.Key);
        Assert.Equal(spelled, a.RegressionName); // the display title stays as typed
    }

    [Fact]
    public void DifferentOffsetsKeepDifferentKeys()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var signed = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=exp +1");
        var unsigned = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=exp +1 unsigned");
        var other = miner.AuDust(SetName.Omega, "Ncpv1 vs. Ncpv0 | fit=exp +2");

        Assert.NotNull(signed);
        Assert.NotNull(unsigned);
        Assert.NotNull(other);
        Assert.NotEqual(signed!.Key, unsigned!.Key);
        Assert.NotEqual(signed.Key, other!.Key);
    }
}
