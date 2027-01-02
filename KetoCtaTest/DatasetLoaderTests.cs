using System.Text;
using DataMiner;
using Keto_Cta;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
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
        Assert.All(subjects, subject => Assert.Equal(2, subject.VisitCount));
    }

    [Fact]
    public void RealDatasetFirstSubjectMatchesTheKnownRow()
    {
        var subject = DatasetLoader.LoadSubjects(Quant)[0];

        Assert.Equal(0, subject.Get("Tps", 0));
        Assert.Equal(0, subject.Get("Tps", 1));
        Assert.Equal(0, subject.Get("Cac", 0));
        Assert.Equal(0, subject.Get("Cac", 1));
        Assert.Equal(9.3, subject.Get("Ncpv", 0));
        Assert.Equal(18.8, subject.Get("Ncpv", 1));
        Assert.Equal(0.004, subject.Get("Pav", 0));
        Assert.Equal(0.007, subject.Get("Pav", 1));
        Assert.True(double.IsNaN(subject.Get("Qangio", 0)));
        Assert.True(double.IsNaN(subject.Get("Heartflow", 0)));
    }

    [Fact]
    public void GoldMinerStillJoinsQangioOnTheSameSubjects()
    {
        var miner = new GoldMiner(Quant, Qangio);
        var withQangio = miner.Omega.Where(e => !double.IsNaN(e.Get("Qangio", 0))).Select(e => e.Id).ToArray();

        Assert.Equal(["2", "48", "53", "82", "85", "86", "87", "93", "96", "100"], withQangio);
        Assert.Equal(14, miner.Omega.Single(e => e.Id == "2").Get("Qangio", 0));
        Assert.Equal(14, miner.Omega.Single(e => e.Id == "2").Get("Qangio", 1));
    }

    [Fact]
    public void ShuffledColumnOrderLoadsTheSameValues()
    {
        const string header =
            "V2_CAC,V1_Percent_Atheroma_Volume,V2_Total_Plaque_Score,V1_CAC,V2_Non_Calcified_Plaque_Volume,V1_Total_Plaque_Score,V2_Percent_Atheroma_Volume,V1_Non_Calcified_Plaque_Volume,V2_Total_Calcified_Plaque_Volume,V1_Total_Calcified_Plaque_Volume";
        const string row = "41,0.004,3,27,18.8,2,0.007,9.3,0.2,0.1";

        var subject = LoadText(header, row)[0];

        Assert.Equal(2, subject.Get("Tps", 0));
        Assert.Equal(3, subject.Get("Tps", 1));
        Assert.Equal(27, subject.Get("Cac", 0));
        Assert.Equal(41, subject.Get("Cac", 1));
        Assert.Equal(9.3, subject.Get("Ncpv", 0));
        Assert.Equal(18.8, subject.Get("Ncpv", 1));
        Assert.Equal(0.1, subject.Get("Tcpv", 0));
        Assert.Equal(0.2, subject.Get("Tcpv", 1));
        Assert.Equal(0.004, subject.Get("Pav", 0));
        Assert.Equal(0.007, subject.Get("Pav", 1));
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

        var subject = LoadText(header, row)[0];

        Assert.Equal(3, subject.VisitCount);
        Assert.Equal(2, subject.Get("Tps", 2));
        Assert.Equal(55, subject.Get("Cac", 2));
        Assert.Equal(30.5, subject.Get("Ncpv", 2));
        Assert.Equal(0.4, subject.Get("Tcpv", 2));
        Assert.Equal(0.011, subject.Get("Pav", 2));
        Assert.True(double.IsNaN(subject.Get("Qangio", 2)));
        // Set membership still uses visits 0 and 1 only: CAC 27 to 40 is Eta.
        Assert.Equal(LeafSetName.Eta, subject.MemberSet);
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
        Assert.Equal(9.3, subjects[0].Get("Ncpv", 0));
        Assert.Equal(18.8, subjects[0].Get("Ncpv", 1));
        Assert.Equal(0.007, subjects[0].Get("Pav", 1));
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
            Assert.Equal(0.004, subjects[0].Get("Pav", 0));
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
        Assert.Equal(1, subjects[1].Get("Tps", 0));
        Assert.Equal(4, subjects[1].Get("Cac", 1));
    }

    [Fact]
    public void BlankMeasureStaysMissingAndKeepsTheSubject()
    {
        var text = string.Join('\n',
            TwoVisitHeader,
            "0,0,0,0,,18.8,0,0,0.004,0.007",
            TwoVisitRow);

        using var reader = new StringReader(text);
        var subjects = DatasetLoader.LoadSubjects(reader);

        Assert.Equal(2, subjects.Count);
        Assert.Equal("1", subjects[0].Id);
        Assert.True(double.IsNaN(subjects[0].Get("Ncpv", 0)));
        Assert.Equal(18.8, subjects[0].Get("Ncpv", 1));
        Assert.Equal("2", subjects[1].Id);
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
