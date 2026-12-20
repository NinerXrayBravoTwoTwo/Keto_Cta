using DataMiner;
using Keto_Cta;

namespace KetoCtaTest;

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

        Assert.Equal(100, miner.Omega.Length);
        foreach (var element in miner.Omega)
        {
            Assert.Equal(2, element.Visits.Count);
            Assert.Equal(0.0, element.Visits[0].Years);
            Assert.Equal(1.0, element.Visits[1].Years);
            Assert.Null(element.Visits[0].VisitDate);
            Assert.Null(element.Visits[1].VisitDate);
        }
    }

    [Fact]
    public void YearsAreStoredPerSubject()
    {
        var subjects = DatasetLoader.LoadSubjects(Quant);
        Assert.All(subjects, subject =>
        {
            Assert.Equal(0.0, subject.Visits[0].Years);
            Assert.Equal(1.0, subject.Visits[1].Years);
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

        var visit = LoadText(header, row)[0].Visits[2];
        Assert.Equal(0.0, LoadText(header, row)[0].Visits[0].Years);
        Assert.Equal(1.0, LoadText(header, row)[0].Visits[1].Years);
        Assert.True(double.IsNaN(visit.Years));
        Assert.Null(visit.VisitDate);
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

        Assert.Equal(0.0, subjects[0].Visits[0].Years);
        Assert.Equal(1.0, subjects[0].Visits[1].Years);
        Assert.Equal(5.75, subjects[0].Visits[2].Years);
        Assert.Equal(0.0, subjects[1].Visits[0].Years);
        Assert.Equal(1.02, subjects[1].Visits[1].Years);
        Assert.Equal(6.1, subjects[1].Visits[2].Years);
        Assert.All(subjects, subject => Assert.All(subject.Visits, visit => Assert.Null(visit.VisitDate)));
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

        Assert.Equal(0.0, subject.Visits[0].Years);
        Assert.Equal(1.0, subject.Visits[1].Years);
    }

    [Fact]
    public void BlankYearsCellIsMissingAndDoesNotDropTheSubject()
    {
        var header = TwoVisitHeader + ",V1_Years,V2_Years";
        var row = TwoVisitRow + ",0,";
        using var reader = new StringReader(header + "\n" + row + "\n");
        var subjects = DatasetLoader.LoadSubjects(reader);

        Assert.Single(subjects);
        Assert.Equal(0.0, subjects[0].Visits[0].Years);
        Assert.True(double.IsNaN(subjects[0].Visits[1].Years));
    }

    [Fact]
    public void YearsIsNotWiredIntoTitlesTdOrPredict()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var element = miner.Omega.Single(e => e.Id == "62");

        // Td and Predict still use the hidden one-year default on Element.
        Assert.Equal(MathUtils.Td(element.Visits[0].Cac, element.Visits[1].Cac).Td, element.TdCac.Td);
        Assert.Equal(
            MathUtils.DblPredict(element.TdCac, element.Visits[1].Cac, 1),
            element.CacPredict);

        var dust = miner.AuDust(SetName.Omega, "Cac1 vs. Cac0");
        Assert.NotNull(dust);
    }

    private static List<Subject> LoadText(string header, string row)
    {
        using var reader = new StringReader(header + "\n" + row + "\n");
        return DatasetLoader.LoadSubjects(reader);
    }
}
