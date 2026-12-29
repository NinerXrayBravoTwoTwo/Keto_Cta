using Keto_Cta;

namespace DataMiner;

/// <summary>
/// Evaluates one title on every active analysis set by calling
/// <see cref="RegressionEvaluator"/> once per set. The set list and order
/// come from <see cref="SetRules.AnalysisSets"/>.
/// </summary>
public sealed class MultiSetEmitter
{
    private readonly RegressionEvaluator _evaluator;

    public MultiSetEmitter(RegressionEvaluator evaluator)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
    }

    /// <summary>
    /// Generates an array of gold dust data based on the specified chart title.
    /// </summary>
    /// <remarks>This method creates gold dust data for every analysis set and filters out any null
    /// entries. The resulting array contains only valid <see cref="Dust"/> objects.</remarks>
    /// <param name="chartTitle">The title of the chart used to generate the gold dust data.</param>
    /// <returns>An array of <see cref="Dust"/> objects representing the gold dust data.  The array will exclude any null values.</returns>
    public Dust[] Emit(string chartTitle)
    {
        return SetRules.AnalysisSets
            .Select(set => _evaluator.Evaluate(set, chartTitle))
            .Where(d => d != null)
            .Cast<Dust>()
            .ToArray();
    }
}
