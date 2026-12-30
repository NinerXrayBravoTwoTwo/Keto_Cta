using DataMiner.TitleGrammar;

namespace KetoCtaTest;

public class TitleModifierTests
{
    [Theory]
    [InlineData("Ncpv1 vs. Cac1", "Ncpv1 vs. Cac1", FitModel.Linear)]
    [InlineData("Ncpv1 vs. Cac1 | fit=linear", "Ncpv1 vs. Cac1", FitModel.Linear)]
    [InlineData("ncpv1 vs cac1 | FIT=Exp", "Ncpv1 vs. Cac1 | fit=exp", FitModel.Exp)]
    [InlineData("Ncpv1 vs. Cac1 | fit=power", "Ncpv1 vs. Cac1 | fit=power", FitModel.Power)]
    [InlineData("Ncpv1 vs. Cac1 | fit=log", "Ncpv1 vs. Cac1 | fit=log", FitModel.Log)]
    [InlineData("Ncpv1 vs. Cac1|fit=exp", "Ncpv1 vs. Cac1 | fit=exp", FitModel.Exp)]
    public void CanonicalSuffixAndFit(string source, string canonical, FitModel fit)
    {
        var parsed = TitleLanguage.Parse(source);
        Assert.Equal(canonical, parsed.CanonicalTitle);
        Assert.Equal("Ncpv1 vs. Cac1", parsed.CanonicalBaseTitle);
        Assert.Equal(fit, parsed.Fit.Model);
        Assert.Null(parsed.Fit.OffsetX);
        Assert.Null(parsed.Fit.OffsetY);
        Assert.False(parsed.Fit.Unsigned);
        Assert.Equal(canonical, TitleLanguage.Canonical(parsed.CanonicalTitle));
    }

    [Fact]
    public void LinearSuffixSharesTheUnsuffixedTitleId()
    {
        var plain = TitleLanguage.Parse("Ncpv1 vs. Cac1");
        var linear = TitleLanguage.Parse("Ncpv1 vs. Cac1 | fit=linear");
        var exp = TitleLanguage.Parse("Ncpv1 vs. Cac1 | fit=exp");

        Assert.Equal(plain.TitleId, linear.TitleId);
        Assert.Equal(plain.TitleId, plain.BaseTitleId);
        Assert.NotEqual(plain.TitleId, exp.TitleId);
        Assert.Equal(plain.TitleId, exp.BaseTitleId);
        Assert.Equal(TitleId.Compute("Ncpv1", "Cac1"), plain.TitleId);
    }

    [Theory]
    [InlineData("Ncpv1 vs. Cac1 | wieght=exp", "unknown modifier 'wieght'")]
    [InlineData("Ncpv1 vs. Cac1 | fit=expo", "fit=expo is not a fit")]
    [InlineData("Ncpv1 vs. Cac1 | fit", "modifier 'fit' needs a value")]
    [InlineData("Ncpv1 vs. Cac1 | fit=", "modifier 'fit' needs a value")]
    [InlineData("Ncpv1 vs. Cac1 | fit=exp, fit=log", "modifier 'fit' is given twice")]
    [InlineData("Ncpv1 vs. Cac1 |", "expected a modifier after '|'")]
    [InlineData("Ln(Ncpv1) vs. Cac1 | fit=exp", "cannot be combined with Ln")]
    [InlineData("Ncpv1 vs. Ln(Cac1) | fit=power", "cannot be combined with Ln")]
    [InlineData("Ncpv1 vs. Ln(Cac1) | fit=log", "already-logged x side")]
    [InlineData("Ncpv1 vs. RankA | fit=exp", "cannot be used with RankA")]
    public void ModifierErrorsNameTheProblem(string source, string fragment)
    {
        var error = Assert.Throws<ParseError>(() => TitleLanguage.Parse(source));
        Assert.Contains(fragment, error.Detail);
    }

    [Fact]
    public void LogFitAllowsLnOnTheDependentSide()
    {
        var parsed = TitleLanguage.Parse("Ln(Ncpv1) vs. Cac1 | fit=log");
        Assert.Equal(FitModel.Log, parsed.Fit.Model);
        Assert.Equal("Ln(Ncpv1) vs. Cac1 | fit=log", parsed.CanonicalTitle);
    }
}
