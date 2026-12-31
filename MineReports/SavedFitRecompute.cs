using DataMiner;
using DataMiner.Store;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;

namespace MineReports;

/// <summary>
/// Re-evaluates a saved <see cref="FitRecord"/> on the current dataset.
/// The store schema is unchanged; ΔAICc and q are recomputed from the
/// surrounding saved rows.
/// </summary>
public static class SavedFitRecompute
{
    public static IReadOnlyList<SavedFitDisplay> ForRun(GoldMiner miner, IResultStore store, string runId)
    {
        ArgumentNullException.ThrowIfNull(miner);
        ArgumentNullException.ThrowIfNull(store);
        var fits = store.FitsForRun(runId);
        var run = store.ReadRuns().LastOrDefault(item => item.RunId == runId);
        var groups = store.ReadGroups()
            .Where(group => group.Declared?.RunId == runId || fits.Any(fit => fit.GroupId == group.GroupId))
            .GroupBy(group => group.GroupId)
            .ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);
        return Recompute(miner, fits, run, groups);
    }

    public static IReadOnlyList<SavedFitDisplay> Recompute(
        GoldMiner miner,
        IReadOnlyList<FitRecord> fits,
        RunRecord? run,
        IReadOnlyDictionary<string, GroupRecord> groups)
    {
        ArgumentNullException.ThrowIfNull(miner);
        ArgumentNullException.ThrowIfNull(fits);
        groups ??= new Dictionary<string, GroupRecord>();

        var currentDataset = StoreIds.DatasetIdFromFiles(miner.QuantPath, miner.QangioPath);
        var datasetChanged = run is not null &&
            !string.Equals(run.DatasetId, currentDataset, StringComparison.OrdinalIgnoreCase);

        var dusts = new List<Dust>();
        var displays = new List<SavedFitDisplay>(fits.Count);
        foreach (var fit in fits)
        {
            var setName = SetOf(fit, groups);
            Dust? dust = null;
            if (fit.Status == "ok" && setName is { } set)
                dust = miner.Evaluator.Evaluate(set, fit.Title);

            var recomputed = dust is not null ? FitRecordFactory.FromDust(dust, fit.RunId, fit.GroupId, fit.NRaw) : null;
            var hashChanged = recomputed is null ||
                !string.Equals(recomputed.ResultHash, fit.ResultHash, StringComparison.OrdinalIgnoreCase);
            var mark = datasetChanged || hashChanged;
            if (dust is not null)
                dusts.Add(dust);

            displays.Add(new SavedFitDisplay(
                fit,
                setName?.ToString(),
                dust,
                mark,
                mark ? "recomputed on the current dataset" : null,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                double.NaN,
                0,
                null,
                null));
        }

        var annotated = FitComparison.Annotate(dusts);
        var byDust = new Dictionary<Dust, ComparedFit>();
        foreach (var row in annotated)
            byDust[row.Dust] = row;

        for (var i = 0; i < displays.Count; i++)
        {
            var display = displays[i];
            if (display.Dust is null || !byDust.TryGetValue(display.Dust, out var compared))
                continue;
            displays[i] = display with
            {
                LogLikelihood = compared.LogLikelihood,
                Aicc = compared.Aicc,
                Bic = compared.Bic,
                DeltaAicc = compared.DeltaAicc,
                Q = compared.Q,
                ExtraParameters = compared.ExtraParameters,
                KMark = compared.KMark,
                GroupLetter = compared.GroupLetter
            };
        }

        return displays;
    }

    private static SetName? SetOf(FitRecord fit, IReadOnlyDictionary<string, GroupRecord> groups)
    {
        if (groups.TryGetValue(fit.GroupId, out var group) &&
            group.Declared?.Name is { } name &&
            Enum.TryParse<SetName>(name, ignoreCase: true, out var set))
            return set;
        return null;
    }
}

public sealed record SavedFitDisplay(
    FitRecord Record,
    string? Set,
    [property: System.Text.Json.Serialization.JsonIgnore]
    Dust? Dust,
    bool Recomputed,
    string? RecomputedNote,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double LogLikelihood,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double Aicc,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double Bic,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double DeltaAicc,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double Q,
    int ExtraParameters,
    string? KMark,
    string? GroupLetter);
