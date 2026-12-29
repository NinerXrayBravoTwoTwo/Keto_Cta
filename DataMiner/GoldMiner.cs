using Keto_Cta;
using System.Collections.Concurrent;

namespace DataMiner;

// Assuming GoldMiner class with DustsQueue
public partial class GoldMiner
{
    public readonly ConcurrentDictionary<Guid, Dust> DustDictionary = new();
    public readonly ConcurrentQueue<string> RegressionNameQueue = new();
    public readonly ConcurrentQueue<Dust> DustQueue = new();
}

/// <summary>
/// Thin front door over <see cref="KetoDataset"/>, <see cref="RegressionEvaluator"/>,
/// and <see cref="MultiSetEmitter"/> so existing callers keep compiling.
/// </summary>
public partial class GoldMiner
{
    public GoldMiner(string ketoCtaPath, string qAngioPath = "")
    {
        Dataset = new KetoDataset(ketoCtaPath, qAngioPath);
        Evaluator = new RegressionEvaluator(Dataset);
        Emitter = new MultiSetEmitter(Evaluator);
    }

    public KetoDataset Dataset { get; }
    public RegressionEvaluator Evaluator { get; }
    public MultiSetEmitter Emitter { get; }

    public string QuantPath => Dataset.QuantPath;
    public string QangioPath => Dataset.QangioPath;
    public Store.MiningRun? ActiveRun { get; set; }

    /// <summary>
    /// Every loaded CSV row, including <see cref="LeafSetName.Ignore"/>.
    /// Analysis and regressions use <see cref="Omega"/> and the other sets.
    /// </summary>
    public Subject[] AllSubjects => Dataset.AllSubjects;
    public Subject[] Ignore => Dataset.Ignore;
    public Subject[] Omega => Dataset.Omega;
    public Subject[] Alpha => Dataset.Alpha;
    public Subject[] Beta => Dataset.Beta;
    public Subject[] Zeta => Dataset.Zeta;
    public Subject[] Gamma => Dataset.Gamma;
    public Subject[] Theta => Dataset.Theta;
    public Subject[] Eta => Dataset.Eta;
    public Subject[] BetaUZeta => Dataset.BetaUZeta;

    public IEnumerable<Subject> Elements => Dataset.Elements;

    public Subject[] SetMembers(SetName setName) => Dataset.SetMembers(setName);

    /// <summary>
    /// Generates an array of gold dust data based on the specified chart title.
    /// </summary>
    /// <remarks>This method creates gold dust data for a predefined set of names and filters out any null
    /// entries. The resulting array contains only valid <see cref="Dust"/> objects.</remarks>
    /// <param name="chartTitle">The title of the chart used to generate the gold dust data.</param>
    /// <returns>An array of <see cref="Dust"/> objects representing the gold dust data.  The array will exclude any null values.</returns>
    public Dust[] GoldDust(string chartTitle) => Emitter.Emit(chartTitle);

    /// <summary>
    /// Generates a <see cref="Dust"/> object for the specified set name and chart title.
    /// </summary>
    /// <param name="setName">The name of the set for which to generate the <see cref="Dust"/> object.</param>
    /// <param name="chartTitle">The title of the chart used to generate the <see cref="Dust"/> object.</param>
    /// <returns>A <see cref="Dust"/> object representing the dust object </returns>
    public Dust? AuDust(SetName setName, string? chartTitle) => Evaluator.Evaluate(setName, chartTitle);

    public void Clear()
    {
        RegressionNameQueue.Clear();
        DustQueue.Clear();
        DustDictionary.Clear();

        Evaluator.ClearCache();
    }
}
