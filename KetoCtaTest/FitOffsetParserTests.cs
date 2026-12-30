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
        Assert.Equal(model == FitModel.Log ? offset : model == FitModel.Power ? offset : null, parsed.Fit.OffsetX);
        Assert.Equal(model == FitModel.Exp ? offset : model == FitModel.Power ? offset : null, parsed.Fit.OffsetY);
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
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10 +y100", "(ln(x), ln(y)) - Pwr +x10 +y100")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10 +y100 unsigned", "(ln(x), ln(y)) - Pwr +x10 +y100 unsigned")]
    public void DecorationsFollowTheAgreedTitleLanguage(string source, string decoration)
    {
        var parsed = TitleLanguage.Parse(source);
        Assert.Equal(decoration, FitModifiers.Decoration(parsed.Fit));
    }

    [Theory]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +10", "Ncpv1 vs. Cac1 | fit=power +10", 10.0, 10.0, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10 +y10", "Ncpv1 vs. Cac1 | fit=power +10", 10.0, 10.0, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +10:10", "Ncpv1 vs. Cac1 | fit=power +10", 10.0, 10.0, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10 +y100", "Ncpv1 vs. Cac1 | fit=power +x10 +y100", 10.0, 100.0, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +10:100", "Ncpv1 vs. Cac1 | fit=power +x10 +y100", 10.0, 100.0, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10 +y100 unsigned", "Ncpv1 vs. Cac1 | fit=power +x10 +y100 unsigned", 10.0, 100.0, true)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x0 +y1 unsigned", "Ncpv1 vs. Cac1 | fit=power +x0 +y1 unsigned", 0.0, 1.0, true)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +X10 +Y100", "Ncpv1 vs. Cac1 | fit=power +x10 +y100", 10.0, 100.0, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +x20", "Ncpv1 vs. Cac1 | fit=log +20", 20.0, null, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +y20", "Ncpv1 vs. Cac1 | fit=exp +20", null, 20.0, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +X20", "Ncpv1 vs. Cac1 | fit=log +20", 20.0, null, false)]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +Y20", "Ncpv1 vs. Cac1 | fit=exp +20", null, 20.0, false)]
    public void DualOffsetRowsCanonicalizeAndFold(
        string source,
        string canonical,
        double? offsetX,
        double? offsetY,
        bool unsigned)
    {
        var parsed = TitleLanguage.Parse(source);
        Assert.Equal(canonical, parsed.CanonicalTitle);
        Assert.Equal(offsetX, parsed.Fit.OffsetX);
        Assert.Equal(offsetY, parsed.Fit.OffsetY);
        Assert.Equal(unsigned, parsed.Fit.Unsigned);
        Assert.Equal(canonical, TitleLanguage.Canonical(parsed.CanonicalTitle));
        Assert.DoesNotContain(":", parsed.CanonicalTitle);
        Assert.Equal(FitModifiers.Describe(parsed.Fit), canonical.Split(" | fit=")[1]);
    }

    [Theory]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10", "power needs both +xa and +ya, or a single +a")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +y10", "power needs both +xa and +ya, or a single +a")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +y10 +x20", "x-then-y order")]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +y20", "fit=log takes only +xa")]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +x20 +y20", "fit=log takes only +xa")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +x20", "fit=exp takes only +ya")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +10:20", "not +a:b")]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +10:20", "not +a:b")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x0 +y1", "signed offset needs a > 0")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10 +y-1", "must not be negative")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +xNaN +y1", "a must be finite")]
    [InlineData("Ncpv1 vs. Cac1 | fit=linear +x10 +y10", "linear takes no offset")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power unsigned", "unsigned needs +a")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x10 +y100 unsigned unsigned", "given twice")]
    public void DualOffsetErrorRows(string source, string fragment)
    {
        var error = Assert.Throws<ParseError>(() => TitleLanguage.Parse(source));
        Assert.Contains(fragment, error.Detail);
    }

    [Theory]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +y20", "+y20")]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +x20 +y20", "+y20")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +x20", "+x20")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp +10:20", "+10:20")]
    [InlineData("Ncpv1 vs. Cac1 | fit=log +10:20", "+10:20")]
    [InlineData("Ncpv1 vs. Cac1 | fit=power +x0 +y1", "0")]
    public void DualOffsetErrorsPointAtTheOffendingToken(string source, string token)
    {
        var error = Assert.Throws<ParseError>(() => TitleLanguage.Parse(source));
        Assert.Equal(token, error.Token);
    }
}
