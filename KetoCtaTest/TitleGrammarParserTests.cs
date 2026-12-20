using DataMiner.TitleGrammar;

namespace KetoCtaTest;

public class TitleGrammarParserTests
{
    [Theory]
    [InlineData("Cac1 vs. Cac0", "Cac1 vs. Cac0")]
    [InlineData("Cac1 vs Cac0", "Cac1 vs. Cac0")]
    [InlineData("Cac1  vs.  Cac0", "Cac1 vs. Cac0")]
    [InlineData("ln(ncpv1)  VS  ln(cac1 - cac0)", "Ln(Ncpv1) vs. Ln(Cac1 - Cac0)")]
    [InlineData("Ln(Cac0) vs. Ln(Ncpv1)", "Ln(Cac0) vs. Ln(Ncpv1)")]
    [InlineData("Cac1/Cac0 vs. Ncpv1", "Cac1/Cac0 vs. Ncpv1")]
    [InlineData("Cac0 / Ncpv1 vs. Cac1", "Cac0/Ncpv1 vs. Cac1")]
    [InlineData("Ln(Tcpv1/Ncpv0) vs. Ln(Cac1/Cac0)", "Ln(Tcpv1/Ncpv0) vs. Ln(Cac1/Cac0)")]
    [InlineData("(Cac1 - Cac0)/Cac0 vs. Cac0", "(Cac1 - Cac0)/Cac0 vs. Cac0")]
    [InlineData("(Cac0) vs. Cac1", "Cac0 vs. Cac1")]
    [InlineData("(Cac0 + Cac1) + Cac0 vs. Cac1", "Cac0 + Cac1 + Cac0 vs. Cac1")]
    [InlineData("-Cac0 ^ 2 vs. Cac1", "-Cac0 ^ 2 vs. Cac1")]
    [InlineData("(Cac0 + Cac1) ^ 2 vs. Cac0", "(Cac0 + Cac1) ^ 2 vs. Cac0")]
    [InlineData("(-Cac0) ^ 2 vs. Cac1", "(-Cac0) ^ 2 vs. Cac1")]
    [InlineData("Cac0 ^ Cac1 ^ 2 vs. Cac0", "Cac0 ^ Cac1 ^ 2 vs. Cac0")]
    [InlineData("(Cac0 ^ Cac1) ^ 2 vs. Cac0", "(Cac0 ^ Cac1) ^ 2 vs. Cac0")]
    [InlineData("2^-3 vs. Cac0", "2 ^ -3 vs. Cac0")]
    [InlineData("Min(Ln(Cac0), Ln(Cac1)) vs. Max(Cac0, Cac1, Cac1)", "Min(Ln(Cac0), Ln(Cac1)) vs. Max(Cac0, Cac1, Cac1)")]
    [InlineData("Td(Cac0, Cac1, Years1 - Years0) vs. Predict(Cac0, Cac1, 1, 1)", "Td(Cac0, Cac1, Years1 - Years0) vs. Predict(Cac0, Cac1, 1, 1)")]
    [InlineData("Cac1 - Cac0 vs. RankA", "Cac1 - Cac0 vs. RankA")]
    [InlineData("RankD vs. Ncpv1 - Ncpv0", "RankD vs. Ncpv1 - Ncpv0")]
    [InlineData("qangio0 vs. years1", "Qangio0 vs. Years1")]
    [InlineData("Zeta[0].Cac[0] vs. Cac0", "Zeta[0].Cac0 vs. Cac0")]
    [InlineData("Zeta-cac[0].Cac0 vs. Cac1", "Zeta-cac[0].Cac0 vs. Cac1")]
    public void CanonicalFormMatchesTheGrammar(string source, string canonical)
    {
        var parsed = TitleLanguage.Parse(source);
        Assert.Equal(canonical, parsed.CanonicalTitle);
        Assert.Equal(canonical, TitleLanguage.Canonical(parsed.CanonicalTitle));
    }

    [Fact]
    public void SpellingVariantsShareOneTitleId()
    {
        var a = TitleLanguage.Parse("ln(ncpv1)  VS  ln(cac0)");
        var b = TitleLanguage.Parse("Ln(Ncpv1) vs. Ln(Cac0)");
        var c = TitleLanguage.Parse("LN(NCPV1) vs LN(CAC0)");
        Assert.Equal(a.TitleId, b.TitleId);
        Assert.Equal(b.TitleId, c.TitleId);
        Assert.Equal(32, a.TitleId.Length);
        Assert.Equal(TitleId.Compute("Ln(Ncpv1)", "Ln(Cac0)"), a.TitleId);
    }

    [Fact]
    public void MinArgumentOrderIsKeptAndChangesTheTitleId()
    {
        var left = TitleLanguage.Parse("Min(Cac0, Cac1) vs. Cac0");
        var right = TitleLanguage.Parse("Min(Cac1, Cac0) vs. Cac0");
        Assert.Equal("Min(Cac0, Cac1) vs. Cac0", left.CanonicalTitle);
        Assert.Equal("Min(Cac1, Cac0) vs. Cac0", right.CanonicalTitle);
        Assert.NotEqual(left.TitleId, right.TitleId);
    }

    [Theory]
    [InlineData("Cac0 vs. Foo1", 10, "unknown variable 'Foo1'")]
    [InlineData("Cac0 vs. Cac2", 10, "'Cac2' has no visit 2")]
    [InlineData("Cac0 vs. Cac", 10, "'Cac' needs a visit number")]
    [InlineData("LnCac0 vs. LnDTcpv", 1, "'LnCac0' is old shorthand; write Ln(Cac0).")]
    [InlineData("Cac0 vs. DCac", 10, "'DCac' is old shorthand; write Cac1 - Cac0.")]
    [InlineData("Cac0 vs. MaxCac", 10, "'MaxCac' is old shorthand; write Max(Cac0, Cac1).")]
    [InlineData("Min(Cac0) vs. Cac1", 1, "Min needs at least 2 arguments, got 1.")]
    [InlineData("Cac0 vs. Td(Cac0, Cac1)", 10, "Td expects 3 arguments, got 2.")]
    [InlineData("Ln(Cac0, Cac1) vs. Cac1", 1, "Ln expects 1 argument, got 2.")]
    [InlineData("Ln(Cac1 + 1) vs. Ln(Cac0 + 1)", 1, "constant added directly inside Ln")]
    [InlineData("GeoMean(Cac0, Cac1) vs. Cac0", 1, "GeoMean is not a function. Use (a * b)^0.5")]
    [InlineData("RankA vs. RankD", 1, "at most one side may be RankA or RankD")]
    public void RejectedFormsReportColumnAndHint(string source, int column, string fragment)
    {
        var error = Assert.Throws<ParseError>(() => TitleLanguage.Parse(source));
        Assert.Equal(column, error.Column);
        Assert.Contains(fragment, error.Detail);
        Assert.IsAssignableFrom<ArgumentException>(error);
    }

    [Fact]
    public void UnknownVariableSuggestsNearestNames()
    {
        var error = Assert.Throws<ParseError>(() => TitleLanguage.Parse("Cac0 vs. Foo1"));
        Assert.NotEmpty(error.Suggestions);
        Assert.True(error.Suggestions.Count <= 3);
    }

    [Fact]
    public void ParserIsNotWiredIntoCreateSelector()
    {
        var selector = new DataMiner.CreateSelector("Ln(Ncpv1) vs. Ln(Cac0)");
        Assert.Equal("Ln(Ncpv1) vs. Ln(Cac0)", selector.Title);
        Assert.Throws<ParseError>(() => TitleLanguage.Parse("LnNcpv1 vs. LnCac0"));
    }

    [Fact]
    public void PrecedenceAndRightAssociativePowerParse()
    {
        var parsed = TitleLanguage.Parse("2 + 3 * 4 ^ 2 vs. -Cac0 ^ 2");
        var dependent = Assert.IsType<ExprSide>(parsed.Dependent);
        var sum = Assert.IsType<BinaryExpr>(Unwrap(dependent.Expression));
        Assert.Equal(BinaryOperator.Add, sum.Operator);
        var product = Assert.IsType<BinaryExpr>(Unwrap(sum.Right));
        Assert.Equal(BinaryOperator.Multiply, product.Operator);
        var power = Assert.IsType<BinaryExpr>(Unwrap(product.Right));
        Assert.Equal(BinaryOperator.Power, power.Operator);

        var regressor = Assert.IsType<ExprSide>(parsed.Regressor);
        var unary = Assert.IsType<UnaryExpr>(Unwrap(regressor.Expression));
        Assert.Equal(UnaryOperator.Minus, unary.Operator);
        Assert.IsType<BinaryExpr>(Unwrap(unary.Operand));
    }

    private static TitleExpr Unwrap(TitleExpr expr)
    {
        while (expr is GroupExpr group)
            expr = group.Inner;
        return expr;
    }
}
