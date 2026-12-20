using System.Text;
using DataMiner;
using Keto_Cta;

namespace KetoCtaTest;

public class DatasetLoaderTests
{
    private static readonly string Quant = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    private static readonly string Qangio = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    private const string TwoVisitHeader =
        "V1_Total_Plaque_Score,V2_Total_Plaque_Score,V1_CAC,V2_CAC,V1_Non_Calcified_Plaque_Volume,V2_Non_Calcified_Plaque_Volume,V1_Total_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V1_Percent_Atheroma_Volume,V2_Percent_Atheroma_Volume";

    private const string TwoVisitRow = "0,0,0,0,9.3,18.8,0,0,0.004,0.007";

    [Fact]
    public void RealDatasetLoadsOneHundredSubjectsWithTwoVisits()
    {
        var subjects = DatasetLoader.LoadSubjects(Quant, ReadQangio());

        Assert.Equal(100, subjects.Count);
        Assert.Equal("1", subjects[0].Id);
        Assert.Equal("100", subjects[99].Id);
        Assert.All(subjects, subject => Assert.Equal(2, subject.Visits.Count));
        Assert.Equal("V1", subjects[0].Visits[0].Id);
        Assert.Equal("V2", subjects[0].Visits[1].Id);
        Assert.Null(subjects[0].Visits[0].VisitDate);
        Assert.Null(subjects[0].Visits[1].VisitDate);
    }

    [Fact]
    public void RealDatasetFirstSubjectMatchesTheKnownRow()
    {
        var subject = DatasetLoader.LoadSubjects(Quant)[0];

        Assert.Equal(0, subject.Visits[0].Tps);
        Assert.Equal(0, subject.Visits[1].Tps);
        Assert.Equal(0, subject.Visits[0].Cac);
        Assert.Equal(0, subject.Visits[1].Cac);
        Assert.Equal(9.3, subject.Visits[0].Ncpv);
        Assert.Equal(18.8, subject.Visits[1].Ncpv);
        Assert.Equal(0.004, subject.Visits[0].Pav);
        Assert.Equal(0.007, subject.Visits[1].Pav);
        Assert.True(double.IsNaN(subject.Visits[0].Qangio));
        Assert.True(double.IsNaN(subject.Visits[0].Heartflow));
    }

    [Fact]
    public void GoldMinerStillJoinsQangioOnTheSameSubjects()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var withQangio = miner.Omega.Where(e => !double.IsNaN(e.Visits[0].Qangio)).Select(e => e.Id).ToArray();

        Assert.Equal(["2", "48", "53", "82", "85", "86", "87", "93", "96", "100"], withQangio);
        Assert.Equal(14, miner.Omega.Single(e => e.Id == "2").Visits[0].Qangio);
        Assert.Equal(14, miner.Omega.Single(e => e.Id == "2").Visits[1].Qangio);
    }

    [Fact]
    public void ShuffledColumnOrderLoadsTheSameValues()
    {
        const string header =
            "V2_CAC,V1_Percent_Atheroma_Volume,V2_Total_Plaque_Score,V1_CAC,V2_Non_Calcified_Plaque_Volume,V1_Total_Plaque_Score,V2_Percent_Atheroma_Volume,V1_Non_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V1_Total_Calcified_Plaque_Volume";
        const string row = "41,0.004,3,27,18.8,2,0.007,9.3,0.2,0.1";

        var subject = LoadText(header, row)[0];

        Assert.Equal(2, subject.Visits[0].Tps);
        Assert.Equal(3, subject.Visits[1].Tps);
        Assert.Equal(27, subject.Visits[0].Cac);
        Assert.Equal(41, subject.Visits[1].Cac);
        Assert.Equal(9.3, subject.Visits[0].Ncpv);
        Assert.Equal(18.8, subject.Visits[1].Ncpv);
        Assert.Equal(0.1, subject.Visits[0].Tcpv);
        Assert.Equal(0.2, subject.Visits[1].Tcpv);
        Assert.Equal(0.004, subject.Visits[0].Pav);
        Assert.Equal(0.007, subject.Visits[1].Pav);
    }

    [Fact]
    public void ThirdVisitHeaderLoadsThreeVisitsWithoutAssumingOrder()
    {
        const string header =
            "V3_CAC,V1_Total_Plaque_Score,V2_CAC,V3_Total_Plaque_Score,V1_CAC,V2_Total_Plaque_Score," +
            "V3_Non_Calcified_Plaque_Volume,V1_Non_Calcified_Plaque_Volume,V2_Non_Calcified_Plaque_Volume," +
            "V1_Total_Calcified_Plaque_Volume,V3_Total_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume," +
            "V2_Percent_Atheroma_Volume,V3_Percent_Atheroma_Volume,V1_Percent_Atheroma_Volume";
        const string row = "55,1,40,2,27,1,30.5,9.3,18.8,0.1,0.4,0.2,0.007,0.011,0.004";

        var subjects = LoadText(header, row);
        var element = subjects[0].ToElement();

        Assert.Equal(3, subjects[0].Visits.Count);
        Assert.Equal(3, element.Visits.Count);
        Assert.Equal("V3", element.Visits[2].Id);
        Assert.Equal(2, element.Visits[2].Tps);
        Assert.Equal(55, element.Visits[2].Cac);
        Assert.Equal(30.5, element.Visits[2].Ncpv);
        Assert.Equal(0.4, element.Visits[2].Tcpv);
        Assert.Equal(0.011, element.Visits[2].Pav);
        Assert.True(double.IsNaN(element.Visits[2].Qangio));
        // Set membership still uses visits 0 and 1 only: CAC 27 to 40 is Eta.
        Assert.Equal(LeafSetName.Eta, element.MemberSet);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void LoaderAcceptsLfAndCrlf(string newline)
    {
        var text = TwoVisitHeader + newline + TwoVisitRow + newline;
        using var reader = new StringReader(text);
        var subjects = DatasetLoader.LoadSubjects(reader);

        Assert.Single(subjects);
        Assert.Equal(9.3, subjects[0].Visits[0].Ncpv);
        Assert.Equal(18.8, subjects[0].Visits[1].Ncpv);
        Assert.Equal(0.007, subjects[0].Visits[1].Pav);
    }

    [Fact]
    public void CrlfFileOnDiskLoadsTheSameAsLf()
    {
        var path = Path.Combine(Path.GetTempPath(), $"keto-cta-crlf-{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllText(path, TwoVisitHeader + "\r\n" + TwoVisitRow + "\r\n", new UTF8Encoding(false));
            var subjects = DatasetLoader.LoadSubjects(path);
            Assert.Single(subjects);
            Assert.Equal(0.004, subjects[0].Visits[0].Pav);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void MissingRequiredColumnReportsTheVisitAndMeasure()
    {
        const string header =
            "V1_Total_Plaque_Score,V2_Total_Plaque_Score,V1_CAC,V1_Non_Calcified_Plaque_Volume,V2_Non_Calcified_Plaque_Volume,V1_Total_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V1_Percent_Atheroma_Volume,V2_Percent_Atheroma_Volume";

        var ex = Assert.Throws<InvalidDataException>(() =>
            DatasetLoader.ParseHeader(header, DataDictionary.Current));
        Assert.Contains("Cac", ex.Message);
        Assert.Contains("V2", ex.Message);
    }

    [Fact]
    public void UnknownHeaderStemIsReported()
    {
        var header = TwoVisitHeader + ",V1_Mystery_Measure";
        var ex = Assert.Throws<InvalidDataException>(() =>
            DatasetLoader.ParseHeader(header, DataDictionary.Current));
        Assert.Contains("Mystery_Measure", ex.Message);
    }

    [Fact]
    public void BadRowIsSkippedAndLaterSubjectIdsStayAlignedWithRowNumbers()
    {
        var text = string.Join('\n',
            TwoVisitHeader,
            TwoVisitRow,
            "not-a-number,0,0,0,9.3,18.8,0,0,0.004,0.007",
            "1,2,3,4,5.5,6.5,7.5,8.5,0.1,0.2");

        using var reader = new StringReader(text);
        var subjects = DatasetLoader.LoadSubjects(reader);

        Assert.Equal(2, subjects.Count);
        Assert.Equal("1", subjects[0].Id);
        Assert.Equal("3", subjects[1].Id);
        Assert.Equal(1, subjects[1].Visits[0].Tps);
        Assert.Equal(4, subjects[1].Visits[1].Cac);
    }

    [Fact]
    public void BlankMeasureKeepsTodaysSkipBehavior()
    {
        var text = string.Join('\n',
            TwoVisitHeader,
            "0,0,0,0,,18.8,0,0,0.004,0.007",
            TwoVisitRow);

        using var reader = new StringReader(text);
        var subjects = DatasetLoader.LoadSubjects(reader);

        Assert.Single(subjects);
        Assert.Equal("2", subjects[0].Id);
    }

    [Fact]
    public void HeaderMapDoesNotDependOnInterleavedVisitOrder()
    {
        var map = DatasetLoader.ParseHeader(TwoVisitHeader, DataDictionary.Current);
        Assert.Equal([1, 2], map.VisitNumbers);
        Assert.Equal(10, map.Columns.Count);
        Assert.Contains(map.Columns, column => column.Header == "V1_CAC" && column.Variable.Name == "Cac");
    }

    private static List<Subject> LoadText(string header, string row)
    {
        using var reader = new StringReader(header + "\n" + row + "\n");
        return DatasetLoader.LoadSubjects(reader);
    }

    private static List<QAngio> ReadQangio()
    {
        var list = new List<QAngio>();
        foreach (var line in File.ReadAllLines(Qangio).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var parts = DatasetLoader.SplitCsvLine(line);
            list.Add(new QAngio(int.Parse(parts[0]), double.Parse(parts[1]), double.Parse(parts[2])));
        }

        return list;
    }
}
