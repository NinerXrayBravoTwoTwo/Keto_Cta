using System.Collections.Concurrent;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;

namespace DataMiner;

/// <summary>
/// One set and one title in, one <see cref="Dust"/> out. Owns the selector
/// cache and the mapping from <see cref="FitSpec"/> to the library constructor.
/// </summary>
public sealed class RegressionEvaluator
{
    private readonly KetoDataset _dataset;
    private readonly ConcurrentDictionary<string, CreateSelector> _selectorCache = new();

    public RegressionEvaluator(KetoDataset dataset)
    {
        _dataset = dataset ?? throw new ArgumentNullException(nameof(dataset));
    }

    /// <summary>
    /// Generates a <see cref="Dust"/> object for the specified set name and chart title.
    /// </summary>
    /// <param name="setName">The name of the set for which to generate the <see cref="Dust"/> object.</param>
    /// <param name="chartTitle">The title of the chart used to generate the <see cref="Dust"/> object.</param>
    /// <returns>A <see cref="Dust"/> object representing the dust object </returns>
    public Dust? Evaluate(SetName setName, string? chartTitle)
    {
        if (chartTitle is null)
            throw new NullReferenceException();

        var data = _dataset.SetMembers(setName);
        if (data.Length == 0)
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
        var regression = FitRegression(finite, selector.Compiled.Parsed.Fit);

        var parsed = selector.Compiled.Parsed;
        var keyTitle = parsed.Fit.HasOffset ? parsed.CanonicalTitle : null;

        return regression.DataPointsCount() < 3 ? null : new Dust(setName, chartTitle, regression, selector.DependentRank, selector.RegressorRank, keyTitle);
    }

    /// <summary>
    /// Finite (id, x, y) rows for one set and title, using the same
    /// <see cref="CreateSelector"/> and finite-value filter as <see cref="Evaluate"/>.
    /// </summary>
    public List<(string id, double x, double y)>? FinitePoints(SetName setName, string chartTitle)
    {
        ArgumentNullException.ThrowIfNull(chartTitle);
        var data = _dataset.SetMembers(setName);
        if (data.Length == 0)
            return null;

        CreateSelector selector;
        try
        {
            selector = new CreateSelector(chartTitle);
        }
        catch (ArgumentException)
        {
            return null;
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

        return selectedData.Where(t =>
            !double.IsNaN(t.x) && !double.IsNaN(t.y) &&
            !double.IsInfinity(t.x) && !double.IsInfinity(t.y)).ToList();
    }

    public void ClearCache() => _selectorCache.Clear();

    /// <summary>
    /// Maps title fit metadata onto the library through <see cref="FitLibrary"/>.
    /// </summary>
    private static RegressionPvalue FitRegression(
        List<(string id, double x, double y)> finite,
        FitSpec fit)
        => FitLibrary.Fit(finite, fit);
}
