namespace DataMiner.Store;

/// <summary>
/// Append-only store for runs, groups, and fits. JSON Lines is the first implementation.
/// </summary>
public interface IResultStore
{
    void AppendRun(RunRecord run);
    void AppendGroup(GroupRecord group);
    void AppendFit(FitRecord fit);

    IReadOnlyList<RunRecord> ReadRuns();
    IReadOnlyList<GroupRecord> ReadGroups();
    IReadOnlyList<FitRecord> ReadFits();

    IReadOnlyList<FitRecord> FitsForRun(string runId);
    IReadOnlyList<FitRecord> FitsForTitle(string titleId);
}
