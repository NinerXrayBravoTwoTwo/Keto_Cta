using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;
using System.Collections.Concurrent;

namespace DataMiner;
// Assuming GoldMiner class with DustsQueue
public partial class GoldMiner
{
    public readonly ConcurrentDictionary<Guid, Dust> DustDictionary = new();
    public readonly ConcurrentQueue<string> RegressionNameQueue = new();
    public readonly ConcurrentQueue<Dust> DustQueue = new();
}

public partial class GoldMiner
{
    public GoldMiner(string ketoCtaPath, string qAngioPath = "")
    {
        QuantPath = ketoCtaPath;
        QangioPath = qAngioPath;
        //var heartflow = ReadHeartflowCsvFile(heartFlowPath); // Placeholder for future Heartflow data integration
        var qangio = ReadQangioCsvFile(qAngioPath);

        var elements = ReadKetoCtaFile(ketoCtaPath, qangio) ??
                       throw new ArgumentException("CSV file returned null elements.", nameof(ketoCtaPath));

        AllSubjects = [.. elements];
        Ignore = AllSubjects.Where(SetRules.IsIgnore).ToArray();
        Omega = SetRules.Members(SetName.Omega, elements);
        Alpha = SetRules.Members(SetName.Alpha, elements);
        Beta = SetRules.Members(SetName.Beta, elements);
        Zeta = SetRules.Members(SetName.Zeta, elements);
        Gamma = SetRules.Members(SetName.Gamma, elements);
        Theta = SetRules.Members(SetName.Theta, elements);
        Eta = SetRules.Members(SetName.Eta, elements);
        BetaUZeta = SetRules.Members(SetName.BetaUZeta, elements);

        _setNameToData = new Dictionary<SetName, Subject[]>
        {
            { SetName.Omega, Omega },
            { SetName.Alpha, Alpha },
            { SetName.Beta, Beta },
            { SetName.Zeta, Zeta },
            { SetName.Gamma, Gamma },
            { SetName.Eta, Eta },
            { SetName.Theta, Theta },
            { SetName.BetaUZeta, BetaUZeta },
        };
    }

    public string QuantPath { get; }
    public string QangioPath { get; }
    public Store.MiningRun? ActiveRun { get; set; }

    /// <summary>
    /// Every loaded CSV row, including <see cref="LeafSetName.Ignore"/>.
    /// Analysis and regressions use <see cref="Omega"/> and the other sets.
    /// </summary>
    public Subject[] AllSubjects;
    public Subject[] Ignore;
    public Subject[] Omega;
    public Subject[] Alpha;
    public Subject[] Beta;
    public Subject[] Zeta;
    public Subject[] Gamma;
    public Subject[] Theta;
    public Subject[] Eta;
    public Subject[] BetaUZeta;

    private readonly Dictionary<SetName, Subject[]> _setNameToData;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CreateSelector> _selectorCache = new();

    #region load Data

    public IEnumerable<Subject> Elements => Omega;

    public Subject[] SetMembers(SetName setName)
        => _setNameToData.TryGetValue(setName, out var data) ? data : [];

    /// <summary>
    /// Reads a Keto-CTA CSV file from the specified path and parses its contents into a list of <see cref="Subject"/> objects.
    /// </summary>
    /// <remarks>The header row names each column with a visit prefix (V1_, V2_, ...) and a measure stem.
    /// Columns are mapped through the data dictionary, so visit count and column order come from the header.
    /// If a row contains invalid numeric data, it is skipped, and a message is logged to the console.</remarks>
    /// <param name="ketoCtaPath">The file path of the CSV file to read. The file must exist and be accessible.</param>
    /// <param name="qAngioData"></param>
    /// <param name="heartFlowData"></param>
    /// <returns>A list of <see cref="Subject"/> objects created from the parsed rows of the CSV file.</returns>
    private static List<Subject> ReadKetoCtaFile(string ketoCtaPath, List<QAngio>? qAngioData = null, List<HeartflowData>? heartFlowData = null)
    {
        _ = heartFlowData;
        return DatasetLoader.LoadSubjects(ketoCtaPath, qAngioData);
    }

    private static List<QAngio> ReadQangioCsvFile(string qAngioPath)
    {
        if (string.IsNullOrEmpty(qAngioPath)) return [];

        var list = new List<QAngio>();
        using var reader = new StreamReader(qAngioPath);
        var lineNumber = 0;
        if (!reader.EndOfStream) reader.ReadLine();
        while (!reader.EndOfStream)
        {
            lineNumber++;

            var line = reader.ReadLine();
#pragma warning disable CS8602
            var values = line.Split(',');
#pragma warning restore CS8602

            try
            {
                var qAngioRow = new QAngio(int.Parse(values[0]), double.Parse(values[1]), double.Parse(values[2]));
                list.Add(qAngioRow);
            }
            catch (FormatException ex)
            {
                Console.WriteLine($"QAngio - Skipping Row {lineNumber + 1}: invalid number format ({ex.Message}).");
            }
        }

        return list;
    }

    private static List<QAngio> ReadHeartflowCsvFile(string heartFlowPath)
    {
        if (string.IsNullOrEmpty(heartFlowPath)) return [];

        var list = new List<QAngio>();
        using var reader = new StreamReader(heartFlowPath);
        var lineNumber = 0;
        if (!reader.EndOfStream) reader.ReadLine();
        while (!reader.EndOfStream)
        {
            lineNumber++;

            var line = reader.ReadLine();
#pragma warning disable CS8602
            var values = line.Split(',');
#pragma warning restore CS8602

            try
            {
                var qAngioRow = new QAngio(int.Parse(values[0]), double.Parse(values[1]), double.Parse(values[2]));
                list.Add(qAngioRow);
            }
            catch (FormatException ex)
            {
                Console.WriteLine($"QAngio - Skipping Row {lineNumber + 1}: invalid number format ({ex.Message}).");
            }
        }

        return list;
    }

    #endregion

    /// <summary>
    /// Generates an array of gold dust data based on the specified chart title.
    /// </summary>
    /// <remarks>This method creates gold dust data for a predefined set of names and filters out any null
    /// entries. The resulting array contains only valid <see cref="Dust"/> objects.</remarks>
    /// <param name="chartTitle">The title of the chart used to generate the gold dust data.</param>
    /// <returns>An array of <see cref="Dust"/> objects representing the gold dust data.  The array will exclude any null values.</returns>
    public Dust[] GoldDust(string chartTitle)
    {
        return new List<Dust?>
        {
            AuDust(SetName.Omega, chartTitle),
            AuDust(SetName.Alpha, chartTitle),
            AuDust(SetName.Zeta, chartTitle),
            AuDust(SetName.Beta, chartTitle),
            AuDust(SetName.Gamma, chartTitle),
            AuDust(SetName.Theta, chartTitle),
            AuDust(SetName.Eta, chartTitle),
            AuDust(SetName.BetaUZeta, chartTitle),
        }.Where(d => d != null).Cast<Dust>().ToArray();
    }

    /// <summary>
    /// Generates a <see cref="Dust"/> object for the specified set name and chart title.
    /// </summary>
    /// <param name="setName">The name of the set for which to generate the <see cref="Dust"/> object.</param>
    /// <param name="chartTitle">The title of the chart used to generate the <see cref="Dust"/> object.</param>
    /// <returns>A <see cref="Dust"/> object representing the dust object </returns>
    public Dust? AuDust(SetName setName, string? chartTitle)
    {
        if (chartTitle is null)
            throw new NullReferenceException();

        if (!_setNameToData.TryGetValue(setName, out var data) || data.Length == 0)
        {
            Console.WriteLine($"No data for set {setName} in chart {chartTitle}");
            return null;
        }

        if (!_selectorCache.TryGetValue(chartTitle.ToLower(), out var selector))
        {
            try
            {
                selector = new CreateSelector(chartTitle);

                if (!selector.IsDepRegByRank)
                    _selectorCache.TryAdd(chartTitle.ToLower(), selector);
            }
            catch (ArgumentException ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Invalid chart title {chartTitle}: {ex.Message} Note that 'vs' must be a separate token with white space separation from dependent vs regressor.");

                return null;
            }
        }

        IEnumerable<(string id, double x, double y)> selectedData;

        if (selector.IsDepRegByRank)
        {
            var mv = new RankSelector(selector, data);
            selectedData = mv.DataPoints.Select(t => (t.id, t.x, t.y));
        }
        else
        {
            selectedData = data.Select(selector.Selector);
        }

        var finite = selectedData.Where(t =>
            !double.IsNaN(t.x) && !double.IsNaN(t.y) &&
            !double.IsInfinity(t.x) && !double.IsInfinity(t.y)).ToList();
        var fit = selector.Compiled.Parsed.Fit;
        var regression = fit == FitModel.Linear
            ? new RegressionPvalue(finite)
            : new RegressionPvalue(finite, FitCurveMap.ToCurveFit(fit), OutOfDomainPoints.Drop);

        return regression.DataPointsCount() < 3 ? null : new Dust(setName, chartTitle, regression, selector.DependentRank, selector.RegressorRank);
    }

    public string[] PrintKetoCtaTd(SetName[] setNames)
    {
        var elements =
            setNames.Length == 0
           ? _setNameToData[SetName.Omega]
           : _setNameToData[setNames[0]];

        const string headerFormat = "{0,-4}{1,8}" +
                                    "{2,7:F0}{3,7:F0}{4,9:F4}" + // Cac0, Cac1, CacPred
                                    "{5,7:F0}{6,7:F0}{7,9:F4}" + // Cac0, Cac1, CacPred
                                    "{8,7:F4}{9,10:F4}{10,12:F4}" + // Ncpv0, Ncpv1, NcpvPred
                                    "{11,14:F3}{12,17:F3}{13,15:F3}{14,15:F3}"; // Td-Cac-years, Td-Tps-years, Td-Ncpv-years, Td-QAngio-yrs,
        const string rowFormat = headerFormat;

        var reportBuffer = new List<string>
        {
            string.Format(
                headerFormat,
                "Id",
                "Set",
                "Cac0",
                "Cac1",
                "CacPred",
                "Tps0",
                "Tps1",
                "TpsPred",
                "Ncpv0",
                "Ncpv1",
                "NcpvPred",
                "Td-Cac-years",
                "Td-Tps-years",
                "Td-Ncpv-years",
                "Td-QAngio-yrs")
        };

        foreach (var element in elements.OrderByDescending(e => TdOf(e, "Cac")))
        {
            reportBuffer.Add(string.Format(
                rowFormat,
                element.Id, // 0
                element.MemberSet,
                FormatNumber(element.Get("Cac", 0), 0),
                FormatNumber(element.Get("Cac", 1), 0),
                FormatNumber(PredictOf(element, "Cac"), 2), // 4

                FormatNumber(element.Get("Tps", 0), 0),
                FormatNumber(element.Get("Tps", 1), 0),
                FormatNumber(PredictOf(element, "Tps"), 2), // 7

                FormatNumber(element.Get("Ncpv", 0), 1),
                FormatNumber(element.Get("Ncpv", 1), 1),
                FormatNumber(PredictOf(element, "Ncpv"), 2), // 10

                FormatNumber(TdOf(element, "Cac").Td, 5),
                FormatNumber(TdOf(element, "Tps").Td, 5),
                FormatNumber(TdOf(element, "Ncpv").Td, 5),
                FormatNumber(TdOf(element, "Qangio").Td, 5) //14
            ));
        }

        return reportBuffer.ToArray();
    }

    private static (double Td, bool isInfinite) TdOf(Subject subject, string measure)
        => MathUtils.Td(subject.Get(measure, 0), subject.Get(measure, 1));

    private static double PredictOf(Subject subject, string measure)
        => MathUtils.DblPredict(TdOf(subject, measure), subject.Get(measure, 1), 1);

    private static string FormatNumber(double value, int precision)
    {
        if (double.IsNaN(value))
        {
            return "NaN".PadLeft(precision + 2); // +2 for decimal point and sign
        }

        if (double.IsInfinity(value))
        {
            return (value > 0 ? "Inf" : "-Inf").PadLeft(precision + 2);
        }

        return value.ToString($"F{precision}").PadLeft(precision + 2);
    }

    public string[] HalfLife(SetName[] resultSetNames)
    {
        // convert SetName into LeafSetName
        LeafSetName[] leafSetNames = resultSetNames.Select(setName => setName switch
            {
                SetName.Zeta => LeafSetName.Zeta,
                SetName.Gamma => LeafSetName.Gamma,
                SetName.Eta => LeafSetName.Eta,
                SetName.Theta => LeafSetName.Theta,
                _ => throw new ArgumentOutOfRangeException(nameof(resultSetNames), $"Unknown SetName: {setName}")
            })
            .ToArray();

        List<string> myData =
        [
            "Id,subSet,Cac 0,Cac 1,Tps 0,Tps 1,Ncpv 0,Ncpv 1"
        ];

        myData.AddRange(from element in Elements
                        where IsSetNameMatch(element.MemberSet, leafSetNames)
                        select $"{element.Id},{element.MemberSet},{element.Get("Cac", 0)},{element.Get("Cac", 1)},{element.Get("Tps", 0)},{element.Get("Tps", 1)},{element.Get("Ncpv", 0)},{element.Get("Ncpv", 1)}");

        var Id = (from element in Elements where IsSetNameMatch(element.MemberSet, leafSetNames) select element.Id)
            .ToList();

        var Cac0 = (from element in Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Cac", 0)).ToList();
        var Cac1 = (from element in Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Cac", 1)).ToList();
        var Tps0 = (from element in Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Tps", 0)).ToList();
        var Tps1 = (from element in Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Tps", 1)).ToList();
        var Ncpv0 = (from element in Elements
                     where IsSetNameMatch(element.MemberSet, leafSetNames)
                     select element.Get("Ncpv", 0)).ToList();
        var Ncpv1 = (from element in Elements
                     where IsSetNameMatch(element.MemberSet, leafSetNames)
                     select element.Get("Ncpv", 1)).ToList();

        myData.AddRange(
        [
            "\n\n# Input dataset\ndata = {",
            "\t\"Id\": [" + string.Join(',', Id) + "],",
            "\t\"Cac0\": [" + string.Join(',', Cac0) + "],",
            "\t\"Cac1\": [" + string.Join(',', Cac1) + "],",
            "\t\"Tps0\": [" + string.Join(',', Tps0)+ "],",
            "\t\"Tps1\": [" + string.Join(',', Tps1) + "],",
            "\t\"Ncpv0\": [" + string.Join(',', Ncpv0) + "],",
            "\t\"Ncpv1\": [" + string.Join(',', Ncpv1) + "]\n}"

        ]);

        return myData.ToArray();
    }

    private static bool IsSetNameMatch(LeafSetName dustSetName, LeafSetName[] setNames)
    {
        return setNames.Length == 0 || setNames.Contains(dustSetName);
    }

    public void Clear()
    {
        RegressionNameQueue.Clear();
        DustQueue.Clear();
        DustDictionary.Clear();

        _selectorCache.Clear();
    }
}
