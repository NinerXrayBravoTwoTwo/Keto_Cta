using Keto_Cta;

namespace DataMiner;

/// <summary>
/// Loaded Keto-CTA rows and the analysis sets built from them. Read-only after
/// construction. HeartFlow reading stays here unused, matching the previous
/// GoldMiner loader.
/// </summary>
public sealed class KetoDataset
{
    private readonly Dictionary<SetName, Subject[]> _setNameToData;

    public KetoDataset(string ketoCtaPath, string qAngioPath = "")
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

    /// <summary>
    /// Every loaded CSV row, including <see cref="LeafSetName.Ignore"/>.
    /// Analysis and regressions use <see cref="Omega"/> and the other sets.
    /// </summary>
    public Subject[] AllSubjects { get; }
    public Subject[] Ignore { get; }
    public Subject[] Omega { get; }
    public Subject[] Alpha { get; }
    public Subject[] Beta { get; }
    public Subject[] Zeta { get; }
    public Subject[] Gamma { get; }
    public Subject[] Theta { get; }
    public Subject[] Eta { get; }
    public Subject[] BetaUZeta { get; }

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
}
