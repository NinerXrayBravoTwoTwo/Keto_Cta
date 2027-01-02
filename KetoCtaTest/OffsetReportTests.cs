using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;
using MineReports;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class OffsetReportTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    private static readonly (double X, double Y)[] Worked =
    [
        (1, 2.0), (2, 2.4), (3, 3.5), (4, 4.1),
        (5, 6.8), (6, 8.2), (7, 11.5), (8, 15.0)
    ];

    [Fact]
    public void SignedLogYOnTheWorkedDatasetHitsThePlainLogLimit()
    {
        var report = OffsetReport.Profile(
            Worked, LogOffsetMode.Signed, LogOffsetProfileAxis.Y, 0.1, 100, null, true);

        Assert.Equal(0, report.BestOffset);
        Assert.Equal(-2.4243260310, report.BestLogLikelihood, 8);
        Assert.Equal(1.22799291575, report.IntervalUpper, 8);
        Assert.False(report.IntervalReachesLinearLimit);
        Assert.True(report.LinearLimitLogLikelihood < report.BestLogLikelihood);
    }

    [Fact]
    public void SignedDropProfileOnBetaUZetaKeepsAllFiftyPoints()
    {
        var miner = new GoldMiner(Quant, Qangio);
        const string title = "Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +100";
        var report = OffsetReport.Build(miner, title, "BetaUZeta", "y", 1, 1000);

        Assert.False(report.NoCommonPointSet);
        Assert.Equal(50, report.N);
        Assert.Equal(9.48, report.BestOffset, 2);
        Assert.Equal(-236.137, report.BestLogLikelihood, 3);
        Assert.NotEqual(0, report.BestOffset);
    }

    [Fact]
    public void UnsignedProfileReturnsNaNWhenTheRetainedSetWouldChange()
    {
        var miner = new GoldMiner(Quant, Qangio);
        const string title = "Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +100 unsigned";
        var report = OffsetReport.Build(miner, title, "BetaUZeta", "shared", 0, 1000);

        Assert.True(report.NoCommonPointSet);
        Assert.True(double.IsNaN(report.BestOffset));
        Assert.Null(report.Suggestion);
        Assert.Contains("no valid result", report.NoCommonPointSetMessage);
    }

    [Theory]
    [InlineData("Cac1 vs. Cac0 | fit=exp", "Beta", "y")]
    [InlineData("Cac1 vs. Cac0 | fit=log", "Beta", "x")]
    [InlineData("Cac1 vs. Cac0 | fit=power +100", "Beta", "shared")]
    [InlineData("Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +100", "BetaUZeta", "y")]
    [InlineData("Cac1 vs. Cac0 | fit=exp +2 unsigned", "Omega", "y")]
    public void EverySuggestedTitleRoundTripsThroughTheCanonicalGrammar(string title, string set, string axis)
    {
        var miner = new GoldMiner(Quant, Qangio);
        var report = OffsetReport.Build(miner, title, set, axis);
        if (report.Suggestion is null)
        {
            Assert.True(report.NoCommonPointSet || report.BestOffset is 0 || double.IsNaN(report.BestOffset));
            return;
        }

        var parsed = TitleLanguage.Parse(report.Suggestion.Title);
        Assert.Equal(parsed.CanonicalTitle, report.Suggestion.Title);
        Assert.DoesNotContain("auto", report.Suggestion.Title, StringComparison.OrdinalIgnoreCase);
        var dust = miner.AuDust(Enum.Parse<SetName>(set), report.Suggestion.Title);
        Assert.NotNull(dust);
        Assert.Equal(dust!.Regression.LogLikelihood, report.Suggestion.LogLikelihood);
    }

    [Fact]
    public void ConsoleTextAndBuilderShareTheSameBestOffset()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var report = OffsetReport.Build(miner, "Cac1 vs. Cac0 | fit=exp", "Beta", "y");
        var text = OffsetReportConsole.Render(report);
        Assert.Contains(report.BestOffset.ToString("G17", System.Globalization.CultureInfo.InvariantCulture), text);
        Assert.Contains("Linear-limit log likelihood", text);
        if (report.Suggestion is not null)
            Assert.Contains(report.Suggestion.Title, text);
    }

    [Fact]
    public void LinearTitleHasNoReport()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var error = Assert.Throws<ArgumentException>(() => OffsetReport.Build(miner, "Cac1 vs. Cac0", "Beta"));
        Assert.Contains("linear", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
