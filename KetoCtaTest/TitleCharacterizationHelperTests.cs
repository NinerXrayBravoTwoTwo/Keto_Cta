using System.Text;
using KetoCtaTest.TitleCharacterization;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class TitleCharacterizationHelperTests
{
    [Fact]
    public void SameValue_OneUlpApart_Matches()
    {
        const double recorded = 0.048790164169432049;
        var current = BitDecrement(recorded);

        Assert.NotEqual(
            BitConverter.DoubleToInt64Bits(recorded),
            BitConverter.DoubleToInt64Bits(current));
        Assert.True(TitleCharacterizationGolden.SameValue(recorded, current));
        Assert.True(TitleCharacterizationGolden.SameValue(current, recorded));
    }

    [Fact]
    public void SameValue_FourUlpsApart_Matches()
    {
        var recorded = 1.0;
        var current = recorded;
        for (var i = 0; i < TitleCharacterizationGolden.MaxUlps; i++)
            current = BitIncrement(current);

        Assert.True(TitleCharacterizationGolden.SameValue(recorded, current));
    }

    [Fact]
    public void SameValue_ClearlyDifferentFiniteValues_DoNotMatch()
    {
        Assert.False(TitleCharacterizationGolden.SameValue(1.0, 1.0000000001));
        Assert.False(TitleCharacterizationGolden.SameValue(0.048790164169432049, 0.048790164169432));

        var recorded = 1.0;
        var fiveUlps = recorded;
        for (var i = 0; i < TitleCharacterizationGolden.MaxUlps + 1; i++)
            fiveUlps = BitIncrement(fiveUlps);

        Assert.False(TitleCharacterizationGolden.SameValue(recorded, fiveUlps));
    }

    [Fact]
    public void SameValue_NaNEqualsOnlyNaN()
    {
        Assert.True(TitleCharacterizationGolden.SameValue(double.NaN, double.NaN));
        Assert.False(TitleCharacterizationGolden.SameValue(double.NaN, 0.0));
        Assert.False(TitleCharacterizationGolden.SameValue(1.0, double.NaN));
        Assert.False(TitleCharacterizationGolden.SameValue(double.NaN, double.PositiveInfinity));
    }

    [Fact]
    public void SameValue_InfinityMatchesOnlySameSignedInfinity()
    {
        Assert.True(TitleCharacterizationGolden.SameValue(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(TitleCharacterizationGolden.SameValue(double.NegativeInfinity, double.NegativeInfinity));
        Assert.False(TitleCharacterizationGolden.SameValue(double.PositiveInfinity, double.NegativeInfinity));
        Assert.False(TitleCharacterizationGolden.SameValue(double.PositiveInfinity, double.MaxValue));
        Assert.False(TitleCharacterizationGolden.SameValue(double.NegativeInfinity, double.MinValue));
    }

    [Fact]
    public void SameValue_SignedZeroStaysDistinct()
    {
        Assert.True(TitleCharacterizationGolden.SameValue(0.0, 0.0));
        Assert.True(TitleCharacterizationGolden.SameValue(-0.0, -0.0));
        Assert.False(TitleCharacterizationGolden.SameValue(0.0, -0.0));
        Assert.False(TitleCharacterizationGolden.SameValue(-0.0, 0.0));
        Assert.False(TitleCharacterizationGolden.SameValue(0.0, -double.Epsilon));
        Assert.False(TitleCharacterizationGolden.SameValue(-0.0, double.Epsilon));

        var fiveUlpsAboveZero = 0.0;
        for (var i = 0; i < TitleCharacterizationGolden.MaxUlps + 1; i++)
            fiveUlpsAboveZero = Math.BitIncrement(fiveUlpsAboveZero);
        Assert.False(TitleCharacterizationGolden.SameValue(0.0, fiveUlpsAboveZero));
    }

    [Fact]
    public void Sha256Hex_CrlfAndLfContentAreEqual()
    {
        var lf = Encoding.UTF8.GetBytes("id,value\n1,2\n3,4\n");
        var crlf = Encoding.UTF8.GetBytes("id,value\r\n1,2\r\n3,4\r\n");

        Assert.Equal(
            TitleCharacterizationPaths.Sha256Hex(lf),
            TitleCharacterizationPaths.Sha256Hex(crlf));
        Assert.Equal(
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(lf)).ToLowerInvariant(),
            TitleCharacterizationPaths.Sha256Hex(crlf));
    }

    [Fact]
    public void Sha256Hex_DifferentContentHashesDiffer()
    {
        var original = Encoding.UTF8.GetBytes("id,value\n1,2\n");
        var changed = Encoding.UTF8.GetBytes("id,value\n1,3\n");
        var crlfChanged = Encoding.UTF8.GetBytes("id,value\r\n1,3\r\n");

        Assert.NotEqual(
            TitleCharacterizationPaths.Sha256Hex(original),
            TitleCharacterizationPaths.Sha256Hex(changed));
        Assert.NotEqual(
            TitleCharacterizationPaths.Sha256Hex(original),
            TitleCharacterizationPaths.Sha256Hex(crlfChanged));
    }

    [Fact]
    public void Sha256Hex_FileHashIgnoresCrlf()
    {
        var lfPath = Path.Combine(Path.GetTempPath(), $"keto-cta-hash-lf-{Guid.NewGuid():N}.csv");
        var crlfPath = Path.Combine(Path.GetTempPath(), $"keto-cta-hash-crlf-{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllBytes(lfPath, "a,b\n1,2\n"u8.ToArray());
            File.WriteAllBytes(crlfPath, "a,b\r\n1,2\r\n"u8.ToArray());

            Assert.Equal(
                TitleCharacterizationPaths.Sha256Hex(lfPath),
                TitleCharacterizationPaths.Sha256Hex(crlfPath));
        }
        finally
        {
            File.Delete(lfPath);
            File.Delete(crlfPath);
        }
    }

    private static double BitIncrement(double value)
        => Math.BitIncrement(value);

    private static double BitDecrement(double value)
        => Math.BitDecrement(value);
}
