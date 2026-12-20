namespace DataMiner.Store;

/// <summary>
/// In-memory store for exploratory runs, which do not need a purpose.
/// </summary>
public sealed class MemoryResultStore : IResultStore
{
    private readonly List<RunRecord> _runs = [];
    private readonly List<GroupRecord> _groups = [];
    private readonly List<FitRecord> _fits = [];
    private readonly object _gate = new();

    public void AppendRun(RunRecord run)
    {
        lock (_gate) _runs.Add(run);
    }

    public void AppendGroup(GroupRecord group)
    {
        lock (_gate) _groups.Add(group);
    }

    public void AppendFit(FitRecord fit)
    {
        lock (_gate) _fits.Add(fit);
    }

    public IReadOnlyList<RunRecord> ReadRuns()
    {
        lock (_gate) return _runs.ToArray();
    }

    public IReadOnlyList<GroupRecord> ReadGroups()
    {
        lock (_gate) return _groups.ToArray();
    }

    public IReadOnlyList<FitRecord> ReadFits()
    {
        lock (_gate) return _fits.ToArray();
    }

    public IReadOnlyList<FitRecord> FitsForRun(string runId)
        => ReadFits().Where(fit => fit.RunId == runId).ToArray();

    public IReadOnlyList<FitRecord> FitsForTitle(string titleId)
        => ReadFits().Where(fit => fit.TitleId == titleId).ToArray();
}
