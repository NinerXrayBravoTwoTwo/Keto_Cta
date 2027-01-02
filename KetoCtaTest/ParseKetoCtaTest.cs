using Keto_Cta;
using LinearRegression;
using System.Text;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class ParseKetoCtaTest(ITestOutputHelper testOutputHelper)
{
    [Fact]
    public void ReadCsvFile_ValidFile_ShouldReturnElementsList()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);
        Assert.NotEmpty(elements);
        Assert.Equal(100, elements.Count);
        Assert.Equal("1", elements[0].Id);
        Assert.Equal("100", elements[99].Id);
    }

    [Theory]
    [InlineData("TestData/keto-cta-quant-and-semi-quant.csv", 100)]
    //[InlineData("TestData/keto-cta-quant-and-semi-quant-empty.csv", 0)]

    public void ReadCsvFile_ValidFile_ShouldReturnCorrectElementCount(string filePath, int expectedCount)
    {
        var elements = ReadCsvFile(filePath);
        Assert.Equal(expectedCount, elements.Count);
    }

    #region DCleery vs DCac
    [Fact]
    public void DoRegressionDNcpvDCac()
    {
        const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(path);

        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);

        testOutputHelper.WriteLine($"\nNcpv1 - Ncpv0 vs Cac1 - Cac0\n");
        var rOmega = RegressionDNcpvDCac(omegas, "Ncpv1 - Ncpv0 vs Cac1 - Cac0 - Omega");
        var rAlphas = RegressionDNcpvDCac(alphas, "Ncpv1 - Ncpv0 vs Cac1 - Cac0 - Alpha");
        var rZeta = RegressionDNcpvDCac(zetas, "Ncpv1 - Ncpv0 vs Cac1 - Cac0 - Zeta");
        var rGamma = RegressionDNcpvDCac(gammas, "Ncpv1 - Ncpv0 vs Cac1 - Cac0 - Gamma");
        var rTheta = RegressionDNcpvDCac(thetas, "Ncpv1 - Ncpv0 vs Cac1 - Cac0 - Theta");
        var rEta = RegressionDNcpvDCac(etas, "Ncpv1 - Ncpv0 vs Cac1 - Cac0 - Etas");
        RegressionPvalue RegressionDNcpvDCac(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();
            dataPoints.AddRange(targetElements.Select(item => ((item.Get("Ncpv", 1) - item.Get("Ncpv", 0)), (item.Get("Cac", 1) - item.Get("Cac", 0)))));
            var regression = new RegressionPvalue(dataPoints);

            testOutputHelper.WriteLine(Message(label, regression));

            return regression;
        }
    }

    [Fact]
    public void DoRegressionLnTpsLnDCac()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);
        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);
        testOutputHelper.WriteLine($"\nLn(Ncpv1 - Ncpv0) vs Ln(Cac1 - Cac0)\n");
        var rOmega = RegressionLnDTpsLnDCac(omegas, "Omega");
        var rAlphas = RegressionLnDTpsLnDCac(alphas, "Alpha");
        var rZeta = RegressionLnDTpsLnDCac(zetas, "Zeta");
        var rGamma = RegressionLnDTpsLnDCac(gammas, "Gamma");
        var rTheta = RegressionLnDTpsLnDCac(thetas, "Theta");
        var rEta = RegressionLnDTpsLnDCac(etas, "Etas");
        return;
        RegressionPvalue RegressionLnDTpsLnDCac(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();
            dataPoints.AddRange(targetElements.Select(item => (MathUtils.Ln(item.Get("Tps", 1) - item.Get("Tps", 0)), MathUtils.Ln(item.Get("Cac", 1) - item.Get("Cac", 0)))));
            var regression = new RegressionPvalue(dataPoints);
            testOutputHelper.WriteLine(Message(label, regression));
            return regression;
        }
    }

    [Fact]
    public void DoRegressionLnDPavLnDCac()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);
        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);
        testOutputHelper.WriteLine($"\nLn(Ncpv1 - Ncpv0) vs Ln(Cac1 - Cac0)\n");
        var rOmega = RegressionLnDNcpvLnDCac(omegas, "Omega");
        var rAlphas = RegressionLnDNcpvLnDCac(alphas, "Alpha");
        var rZeta = RegressionLnDNcpvLnDCac(zetas, "Zeta");
        var rGamma = RegressionLnDNcpvLnDCac(gammas, "Gamma");
        var rTheta = RegressionLnDNcpvLnDCac(thetas, "Theta");
        var rEta = RegressionLnDNcpvLnDCac(etas, "Etas");
        return;
        RegressionPvalue RegressionLnDNcpvLnDCac(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();
            dataPoints.AddRange(targetElements.Select(item => (MathUtils.Ln(item.Get("Pav", 1) - item.Get("Pav", 0)), MathUtils.Ln(item.Get("Cac", 1) - item.Get("Cac", 0)))));
            var regression = new RegressionPvalue(dataPoints);
            testOutputHelper.WriteLine(Message(label, regression));
            return regression;
        }
    }

    [Fact]
    public void DoRegressionLnDTcpvLnDCac()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);
        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);
        testOutputHelper.WriteLine($"\nLn(Ncpv1 - Ncpv0) vs Ln(Cac1 - Cac0)\n");
        var rOmega = RegressionLnDTcpvLnDCac(omegas, "Omega");
        var rAlphas = RegressionLnDTcpvLnDCac(alphas, "Alpha");
        var rZeta = RegressionLnDTcpvLnDCac(zetas, "Zeta");
        var rGamma = RegressionLnDTcpvLnDCac(gammas, "Gamma");
        var rTheta = RegressionLnDTcpvLnDCac(thetas, "Theta");
        var rEta = RegressionLnDTcpvLnDCac(etas, "Etas");
        return;
        RegressionPvalue RegressionLnDTcpvLnDCac(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();
            dataPoints.AddRange(targetElements.Select(item => (MathUtils.Ln(item.Get("Tcpv", 1) - item.Get("Tcpv", 0)), MathUtils.Ln(item.Get("Cac", 1) - item.Get("Cac", 0)))));
            var regression = new RegressionPvalue(dataPoints);
            testOutputHelper.WriteLine(Message(label, regression));
            return regression;
        }
    }

    #endregion

    #region v1-Log  vs. v2-Log
    [Fact]
    public void DoRegressionLnDNcpvLnDCac()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);

        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);

        testOutputHelper.WriteLine($"\nLnNcpv vs LnCac\n");
        var rOmega = RegressionLnNcpvLnDCac(omegas, "Omega");
        var rAlphas = RegressionLnNcpvLnDCac(alphas, "Alpha");
        var rZeta = RegressionLnNcpvLnDCac(zetas, "Zeta");
        var rGamma = RegressionLnNcpvLnDCac(gammas, "Gamma");
        var rTheta = RegressionLnNcpvLnDCac(thetas, "Theta");
        var rEta = RegressionLnNcpvLnDCac(etas, "Etas");

        PrintTable(thetas, "Set Theta");
        PrintTable(etas, "Set Eta");

        return;

        RegressionPvalue RegressionLnNcpvLnDCac(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();

            dataPoints.AddRange(targetElements.Select(item => (MathUtils.Ln(item.Get("Ncpv", 1) - item.Get("Ncpv", 0)), LnDCp: MathUtils.Ln(item.Get("Cac", 1) - item.Get("Cac", 0)))));

            var regression = new RegressionPvalue(dataPoints);

            testOutputHelper.WriteLine(Message(label, regression));

            return regression;
        }
    }

    [Fact]
    public void DoRegressLnV1V2Ncpv()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);

        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);

        //LnNcpv1 vs LnNcpv2
        testOutputHelper.WriteLine("\nLnNcpv vs LnCac\n");
        var sOmegas = RegressLnV1V2Ncpv(omegas, "Omega V1 vs V2 Ncpv");
        var sAlphas = RegressLnV1V2Ncpv(alphas, "Alpha V1 vs V2 Ncpv");
        var sZetas = RegressLnV1V2Ncpv(zetas, "Zeta V1 vs V2 Ncpv");
        var sGammas = RegressLnV1V2Ncpv(gammas, "Gamma V1 vs V2 Ncpv");
        var sThetas = RegressLnV1V2Ncpv(thetas, "Theta V1 vs V2 Ncpv");
        var sEtas = RegressLnV1V2Ncpv(etas, "Eta V1 vs V2 Ncpv");

        // Generate a .csv list for favorite stacked plaque graph
        // X= col 1 - id + v1.ncpv +v2.deltaNcpv 

        //// Stacked NCPV bar graph dumper
        //testOutputHelper.WriteLine("\n\index, v1.Ncpv, DNcpv,v1.LnNcpv, LnDNcpv");
        //foreach (var item in omegas)
        //    testOutputHelper.WriteLine($"{item.Id},{item.Visits[0].Ncpv:F4}, {(item.Get("Ncpv", 1) - item.Get("Ncpv", 0)):F4}, {item.Ln(item.Visits[0].Ncpv):F4}, {MathUtils.Ln(item.Get("Ncpv", 1) - item.Get("Ncpv", 0)):F4}");

        testOutputHelper.WriteLine("\nZeta\n");

        testOutputHelper.WriteLine(
             "index, "
             + "v1.LnNcpv, v2.LnCpv, "
             + "v1.Ncpv, v2.Ncpv, "
             + "v1.Tps, v2.Tps, "
             + "v1.Cac, v2.Cac, "
             + "DTps, DCac, DNcpv, DTcpv, DPav, Regressed Metrics"); // if (cac2 < cac1 || tps2 < tps1 || ncpv1 < ncpv2 || ... ) then zeta   

        // Lnv1.ncpv vs Lnv2.v2.Ncpv
        foreach (var item in zetas)
        {
            var sb = new StringBuilder();
            var dTps = item.Get("Tps", 1) - item.Get("Tps", 0);
            var dCac = item.Get("Cac", 1) - item.Get("Cac", 0);
            var dNcpv = item.Get("Ncpv", 1) - item.Get("Ncpv", 0);
            var dTcpv = item.Get("Tcpv", 1) - item.Get("Tcpv", 0);
            var dPav = item.Get("Pav", 1) - item.Get("Pav", 0);

            if (dTps < 0) sb.Append("Tps ");
            if (dCac < 0) sb.Append("Cac ");
            if (dNcpv < 0) sb.Append("Ncpv ");
            if (dTcpv < 0) sb.Append("Tcpv ");
            if (dPav < 0) sb.Append("Pav ");

            testOutputHelper.WriteLine(
                $"{item.Id},{MathUtils.Ln(item.Get("Ncpv", 0)):F4}, {MathUtils.Ln(item.Get("Ncpv", 1)):F4}, "
                + $"{item.Get("Ncpv", 0):F4}, {item.Get("Ncpv", 1):F4}, "
                + $"{item.Get("Tps", 0):F4}, {item.Get("Tps", 1):F4}, "
                + $"{item.Get("Cac", 0):F4}, {item.Get("Cac", 1):F4}, "
                + $"{dTps:F4}, {dCac:F4}, {dNcpv:F4}, {dTcpv:F4}, {dPav:F4}, {sb}"
            );
        }

        return;


        RegressionPvalue RegressLnV1V2Ncpv(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();

            dataPoints.AddRange(targetElements.Select(
                item => (MathUtils.Ln(item.Get("Ncpv", 0)), MathUtils.Ln(item.Get("Ncpv", 1)))));

            var regression = new RegressionPvalue(dataPoints);

            testOutputHelper.WriteLine(Message(label, regression));

            return regression;
        }
    }
    #endregion

    #region v1 vs. v2 
    [Fact]
    public void DoRegressionV1V2Tps()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);

        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);

        testOutputHelper.WriteLine("\nV1 vs V2, Tps\n");
        var rOmega = RegressionV1V2Tps(omegas, "Omega");
        var rAlphas = RegressionV1V2Tps(alphas, "Alpha");
        var rZeta = RegressionV1V2Tps(zetas, "Zeta");
        var rGamma = RegressionV1V2Tps(gammas, "Gamma");
        var rTheta = RegressionV1V2Tps(thetas, "Theta");
        var rEta = RegressionV1V2Tps(etas, "Etas");

        return;


        RegressionPvalue RegressionV1V2Tps(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();
            dataPoints.AddRange(targetElements.Select(item =>
                ((double)item.Get("Tps", 0), (double)item.Get("Tps", 1))));

            var regression = new RegressionPvalue(dataPoints);

            testOutputHelper.WriteLine(Message(label, regression));

            return regression;
        }
    }

    [Fact]
    public void DoRegressionV1V2Cac()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);

        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);

        testOutputHelper.WriteLine($"\nV1 vs V2, Cac\n");
        var rOmega = RegressionV1V2Cac(omegas, "Omega");
        var rAlphas = RegressionV1V2Cac(alphas, "Alpha");
        var rZeta = RegressionV1V2Cac(zetas, "Zeta");
        var rGamma = RegressionV1V2Cac(gammas, "Gamma");
        var rTheta = RegressionV1V2Cac(thetas, "Theta");
        var rEta = RegressionV1V2Cac(etas, "Etas");

        return;


        RegressionPvalue RegressionV1V2Cac(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();

            dataPoints.AddRange(targetElements.Select(item =>
               ((double)item.Get("Cac", 0), (double)item.Get("Cac", 1))));

            var regression = new RegressionPvalue(dataPoints);

            testOutputHelper.WriteLine(Message(label, regression));


            return regression;
        }
    }

    [Fact]
    public void DoRegressionV1V2Tcpv()
    {
        const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
        var elements = ReadCsvFile(filePath);

        var omegas = Elements(elements,
            out var alphas,
            out var zetas,
            out var gammas,
            out var thetas,
            out var etas);

        testOutputHelper.WriteLine($"\nV1 vs V2, Tcp\n");
        var rOmega = RegressionV1V2Tcpv(omegas, "Omega");
        var rAlphas = RegressionV1V2Tcpv(alphas, "Alpha");
        var rZeta = RegressionV1V2Tcpv(zetas, "Zeta");
        var rGamma = RegressionV1V2Tcpv(gammas, "Gamma");
        var rTheta = RegressionV1V2Tcpv(thetas, "Theta");
        var rEta = RegressionV1V2Tcpv(etas, "Etas");

        return;


        RegressionPvalue RegressionV1V2Tcpv(IEnumerable<Subject> targetElements, string label)
        {
            var dataPoints = new List<(double x, double y)>();

            dataPoints.AddRange(targetElements.Select(item =>
                (item.Get("Tcpv", 0), item.Get("Tcpv", 1))));

            var regression = new RegressionPvalue(dataPoints);
            testOutputHelper.WriteLine(Message(label, regression));


            return regression;
        }
    }
    #endregion

    private Subject[] Elements(List<Subject> elements, out Subject[] alphas, out Subject[] zetas, out Subject[] gammas,
        out Subject[] thetas, out Subject[] etas)
    {
        var omegas = elements.Where(e => e.MemberSet is LeafSetName.Zeta or LeafSetName.Gamma or LeafSetName.Theta or LeafSetName.Eta).ToArray();

        alphas = elements.Where(e => e.MemberSet is LeafSetName.Theta or LeafSetName.Eta or LeafSetName.Gamma).ToArray();
        zetas = elements.Where(e => e.MemberSet == LeafSetName.Zeta).ToArray();
        gammas = elements.Where(e => e.MemberSet == LeafSetName.Gamma).ToArray();
        thetas = elements.Where(e => e.MemberSet == LeafSetName.Theta).ToArray();
        etas = elements.Where(e => e.MemberSet == LeafSetName.Eta).ToArray();

        testOutputHelper.WriteLine($"omega count: {omegas.Length}");
        testOutputHelper.WriteLine($"alpha count: {alphas.Length}");
        testOutputHelper.WriteLine($"zeta count: {zetas.Length}");
        testOutputHelper.WriteLine($"gamma count: {gammas.Length}");
        testOutputHelper.WriteLine($"Theta count: {thetas.Length}");
        testOutputHelper.WriteLine($"Eta count: {etas.Length}");
        return omegas;
    }

    private void PrintTable(Subject[] setElements, string label)
    {
        testOutputHelper.WriteLine(
            $"\n{label}\n"
            + "index, "
            + "LnNcpv, LnCac, "

            + "v1.Ncpv, v2.Ncpv, "
            + "v1.Cac, v2.Cac, "
            + "v1.Tps, v2.Tps, "
            + "v1.Pav, v2.Pav, "
            + "v1.Tcpv, v2.Tcpv, "
            + "DTps, DCac, DNcpv, DTcpv, DPav"); // if (cac2 < cac1 || tps2 < tps1 || ncpv1 < ncpv2 || ... ) then zeta   


        // Lnv1.ncpv vs Lnv2.v2.Ncpv
        foreach (var item in setElements)
        {
            testOutputHelper.WriteLine(
                $"{item.Id},{MathUtils.Ln(item.Get("Ncpv", 1) - item.Get("Ncpv", 0)):F4}, {MathUtils.Ln(item.Get("Cac", 1) - item.Get("Cac", 0)):F4}, "
                + $"{item.Get("Ncpv", 0):F4}, {item.Get("Ncpv", 1):F4}, "
                + $"{item.Get("Cac", 0):F4}, {item.Get("Cac", 1):F4}, "
                + $"{item.Get("Tps", 0):F4}, {item.Get("Tps", 1):F4}, "
                + $"{item.Get("Pav", 0):F4}, {item.Get("Pav", 1):F4}, "
                + $"{item.Get("Tcpv", 0):F4}, {item.Get("Tcpv", 1):F4}, "
                + $"{item.Get("Tps", 1) - item.Get("Tps", 0):F4}, {item.Get("Cac", 1) - item.Get("Cac", 0):F4}, {item.Get("Ncpv", 1) - item.Get("Ncpv", 0):F4}, {item.Get("Tcpv", 1) - item.Get("Tcpv", 0):F4}, {item.Get("Pav", 1) - item.Get("Pav", 0):F4}"
            );
        }
    }

    private static string Message(string label, RegressionPvalue regression)
    {
        return $"'{label}' slope: {regression.Slope:F5} N: {regression.N} R2: {regression.RSquared:F5} PValue: {regression.PValue:F5} Y-intercept: {regression.YIntercept:F4}";
    }

    private static List<Subject> ReadCsvFile(string path)
        => DatasetLoader.LoadSubjects(path);
}