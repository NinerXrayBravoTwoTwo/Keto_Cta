using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class YearsIntervalTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    private const string TwoVisitHeader =
        "V1_Total_Plaque_Score,V2_Total_Plaque_Score,V1_CAC,V2_CAC,V1_Non_Calcified_Plaque_Volume,V2_Non_Calcified_Plaque_Volume,V1_Total_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V1_Percent_Atheroma_Volume,V2_Percent_Atheroma_Volume";

    private const string TwoVisitRow = "0,0,0,0,9.3,18.8,0,0,0.004,0.007";

    [Fact]
    public void RealDatasetUsesTheStudyGuaranteeWithoutReadingDates()
    {
        var miner = new GoldMiner(Quant, Qangio);

        Assert.Equal(99, miner.Omega.Length);
        foreach (var subject in miner.Omega)
        {
            Assert.Equal(2, subject.VisitCount);
            Assert.Equal(0.0, subject.Years(0));
            Assert.Equal(1.0, subject.Years(1));
        }
    }

    [Fact]
    public void YearsAreStoredPerSubject()
    {
        var subjects = DatasetLoader.LoadSubjects(Quant);
        Assert.All(subjects, subject =>
        {
            Assert.Equal(0.0, subject.Years(0));
            Assert.Equal(1.0, subject.Years(1));
        });
    }

    [Fact]
    public void ThirdVisitWithoutAnIntervalColumnLeavesYearsMissing()
    {
        const string header =
            "V1_Total_Plaque_Score,V2_Total_Plaque_Score,V3_Total_Plaque_Score," +
            "V1_CAC,V2_CAC,V3_CAC," +
            "V1_Non_Calcified_Plaque_Volume,V2_Non_Calcified_Plaque_Volume,V3_Non_Calcified_Plaque_Volume," +
            "V1_Total_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V3_Total_Calcified_Plaque_Volume," +
            "V1_Percent_Atheroma_Volume,V2_Percent_Atheroma_Volume,V3_Percent_Atheroma_Volume";
        const string row = "1,1,2,27,40,55,9.3,18.8,30.5,0.1,0.2,0.4,0.004,0.007,0.011";

        var subject = LoadText(header, row)[0];
        Assert.Equal(0.0, subject.Years(0));
        Assert.Equal(1.0, subject.Years(1));
        Assert.True(double.IsNaN(subject.Years(2)));
    }

    [Fact]
    public void IntervalColumnsAreReadPerSubjectAndIgnoreColumnOrder()
    {
        const string header =
            "V2_Years,V1_CAC,V3_Years,V2_CAC,V1_Years,V3_CAC," +
            "V1_Total_Plaque_Score,V2_Total_Plaque_Score,V3_Total_Plaque_Score," +
            "V1_Non_Calcified_Plaque_Volume,V2_Non_Calcified_Plaque_Volume,V3_Non_Calcified_Plaque_Volume," +
            "V1_Total_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V3_Total_Calcified_Plaque_Volume," +
            "V1_Percent_Atheroma_Volume,V2_Percent_Atheroma_Volume,V3_Percent_Atheroma_Volume";
        const string row1 = "1.0,27,5.75,40,0,55,1,1,2,9.3,18.8,30.5,0.1,0.2,0.4,0.004,0.007,0.011";
        const string row2 = "1.02,0,6.1,0,0,0,0,0,0,9.3,18.8,20.0,0,0,0,0.004,0.007,0.008";

        using var reader = new StringReader(header + "\n" + row1 + "\n" + row2 + "\n");
        var subjects = DatasetLoader.LoadSubjects(reader);

        Assert.Equal(0.0, subjects[0].Years(0));
        Assert.Equal(1.0, subjects[0].Years(1));
        Assert.Equal(5.75, subjects[0].Years(2));
        Assert.Equal(0.0, subjects[1].Years(0));
        Assert.Equal(1.02, subjects[1].Years(1));
        Assert.Equal(6.1, subjects[1].Years(2));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void YearsLoaderAcceptsLfAndCrlf(string newline)
    {
        var header = TwoVisitHeader + ",V2_Years,V1_Years";
        var row = TwoVisitRow + ",1.0,0";
        using var reader = new StringReader(header + newline + row + newline);
        var subject = DatasetLoader.LoadSubjects(reader)[0];

        Assert.Equal(0.0, subject.Years(0));
        Assert.Equal(1.0, subject.Years(1));
    }

    [Fact]
    public void BlankYearsCellIsMissingAndDoesNotDropTheSubject()
    {
        var header = TwoVisitHeader + ",V1_Years,V2_Years";
        var row = TwoVisitRow + ",0,";
        using var reader = new StringReader(header + "\n" + row + "\n");
        var subjects = DatasetLoader.LoadSubjects(reader);

        Assert.Single(subjects);
        Assert.Equal(0.0, subjects[0].Years(0));
        Assert.True(double.IsNaN(subjects[0].Years(1)));
    }

    [Fact]
    public void TitlesReadYearsAndTdUsesTheExplicitInterval()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var subject = miner.Omega.Single(e => e.Id == "62");

        var years = TitleCompiler.Compile("Years1 vs. Years0").Evaluate(subject);
        Assert.Equal(1.0, years.y);
        Assert.Equal(0.0, years.x);

        var td = TitleCompiler.Compile("Td(Cac0, Cac1, Years1 - Years0) vs. Cac0").Evaluate(subject);
        Assert.Equal(MathUtils.Td(subject.Get("Cac", 0), subject.Get("Cac", 1), 1).Td, td.y);

        var predict = TitleCompiler.Compile("Predict(Cac0, Cac1, 1, 1) vs. Cac0").Evaluate(subject);
        var expected = MathUtils.DblPredict(
            MathUtils.Td(subject.Get("Cac", 0), subject.Get("Cac", 1), 1),
            subject.Get("Cac", 1),
            1);
        Assert.Equal(expected, predict.y);

        var dust = miner.AuDust(SetName.Omega, "Cac1 vs. Cac0");
        Assert.NotNull(dust);
    }

    private static List<Subject> LoadText(string header, string row)
    {
        using var reader = new StringReader(header + "\n" + row + "\n");
        return DatasetLoader.LoadSubjects(reader);
    }
}
