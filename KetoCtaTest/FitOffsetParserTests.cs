using DataMiner.TitleGrammar;

namespace KetoCtaTest;

public class FitOffsetParserTests
{
    [Theory]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp", "Ncpv1 vs. Cac1 | fit=exp", FitModel.Exp, null, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0.5", "Ncpv1 vs. Cac1 | fit=exp +0.5", FitModel.Exp, 0.5, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0.5 unsigned", "Ncpv1 vs. Cac1 | fit=exp +0.5 unsigned", FitModel.Exp, 0.5, true)]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0 unsigned", "Ncpv1 vs. Cac1 | fit=exp +0 unsigned", FitModel.Exp, 0.0, true)]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0.50", "Ncpv1 vs. Cac1 | fit=exp +0.5", FitModel.Exp, 0.5, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +1e-3", "Ncpv1 vs. Cac1 | fit=exp +0.001", FitModel.Exp, 0.001, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +1 UNSIGNED", "Ncpv1 vs. Cac1 | fit=log +1 unsigned", FitModel.Log, 1.0, true)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +2", "Ncpv1 vs. Cac1 | fit=power +2", FitModel.Power, 2.0, false)]
    [InlineData("Ncpv1 vs. Cac1|fit=exp+0.5", "Ncpv1 vs. Cac1 | fit=exp +0.5", FitModel.Exp, 0.5, false)]
    public void SpecRowsAndCanonicalOffsets(string source, string canonical, FitModel model, double? offset, bool unsigned)
    {
        var parsed = TitleLanguage.Parse(source);
        Assert.Equal(canonical, parsed.CanonicalTitle);
        Assert.Equal(model, parsed.Fit.Model);
        Assert.Equal(offset, parsed.Fit.Offset);
        Assert.Equal(unsigned, parsed.Fit.Unsigned);
        Assert.Equal(canonical, TitleLanguage.Canonical(parsed.CanonicalTitle));
    }

    [Theory]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0", "signed offset needs a > 0")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp unsigned", "unsigned needs +a")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp -0.5", "must not be negative")]
    [InlineData("Ncpv1 vs. Cac1 | fit=linear +0.5", "linear takes no offset")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +NaN", "a must be finite")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +Infinity", "a must be finite")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp + 0.5", "+0.5")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp unsigned +0.5", "unsigned needs +a")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0.5 +1", "given twice")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0.5 unsigned unsigned", "given twice")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0.5 extra", "unknown trailing token")]
    [InlineData("Ncpv1 vs. Cac1 | fit=linear unsigned", "unsigned needs +a")]
    [InlineData("Ln(Ncpv1) vs. Cac1 | fit=exp +0.5", "cannot be combined with Ln")]
    [InlineData("Ncpv1 vs. Ln(Cac1) | fit=power +1 unsigned", "cannot be combined with Ln")]
    [InlineData("Ncpv1 vs. Ln(Cac1) | fit=log +0.5", "already-logged x side")]
    [InlineData("Ncpv1 vs. RankA | fit=exp +1", "cannot be used with RankA")]
    public void SpecErrorRowsAndTokenOrder(string source, string fragment)
    {
        var error = Assert.Throws<ParseError>(() => TitleLanguage.Parse(source));
        Assert.Contains(fragment, error.Detail);
    }

    [Fact]
    public void OffsetTitlesGetDistinctTitleIdsAndKeepTheBaseId()
    {
        var plain = TitleLanguage.Parse("Ncpv1 vs. Cac1 | fit=exp");
        var half = TitleLanguage.Parse("Ncpv1 vs. Cac1 | fit=exp +0.5");
        var one = TitleLanguage.Parse("Ncpv1 vs. Cac1 | fit=exp +1");
        var unsigned = TitleLanguage.Parse("Ncpv1 vs. Cac1 | fit=exp +0.5 unsigned");
        var padded = TitleLanguage.Parse("Ncpv1 vs. Cac1 | fit=exp +0.50");

        Assert.Equal(plain.BaseTitleId, half.BaseTitleId);
        Assert.NotEqual(plain.TitleId, half.TitleId);
        Assert.NotEqual(half.TitleId, one.TitleId);
        Assert.NotEqual(half.TitleId, unsigned.TitleId);
        Assert.Equal(half.TitleId, padded.TitleId);
        Assert.Equal(TitleId.Compute("Ncpv1", "Cac1", " | fit=exp"), plain.TitleId);
    }

    [Theory]
    [InlineData("Ncpv1 vs. Cac1", "(x, y)")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp", "(x, ln(y)) - Exp")]
    [InlineData("Ncpv1 vs. Cac1 | fit=log", "(ln(x), y) - Log")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power", "(ln(x), ln(y)) - Pwr")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +0.5", "(x, ln(y)) - Exp +0.5")]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +0 unsigned", "(ln(x), y) - Log +0 unsigned")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +1 unsigned", "(ln(x), ln(y)) - Pwr +1 unsigned")]
    public void DecorationsFollowTheAgreedTitleLanguage(string source, string decoration)
    {
        var parsed = TitleLanguage.Parse(source);
        Assert.Equal(decoration, FitModifiers.Decoration(parsed.Fit));
    }
}
