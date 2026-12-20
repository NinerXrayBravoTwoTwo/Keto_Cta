using Keto_Cta;

namespace DataMiner.Store;

/// <summary>
/// One mining run. A saved run needs a purpose and writes JSON Lines.
/// An exploratory run stays in memory.
/// </summary>
public sealed class MiningRun
{
    private readonly GoldMiner _miner;
    private readonly HashSet<string> _writtenGroups = new(StringComparer.Ordinal);

    public MiningRun(GoldMiner miner, IResultStore store, string? purpose, string app, bool saved)
    {
        _miner = miner;
        Store = store;
        Saved = saved;
        if (saved && string.IsNullOrWhiteSpace(purpose))
            throw new ArgumentException("A purpose is required when a run is saved to the mining store.");

        var datasetId = StoreIds.DatasetIdFromFiles(miner.QuantPath, miner.QangioPath);
        Run = new RunRecord
        {
            RunId = StoreIds.NewRunId(),
            CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
            Status = "running",
            Purpose = string.IsNullOrWhiteSpace(purpose) ? null : purpose.Trim(),
            App = app,
            DatasetId = datasetId,
            DatasetFiles = DatasetFiles(miner),
            LrVersion = typeof(LinearRegression.RegressionPvalue).Assembly.GetName().Version?.ToString(),
            KetoCtaCommit = Environment.GetEnvironmentVariable("KETO_CTA_COMMIT")
        };
        Store.AppendRun(Run);
        WriteGroups();
    }

    public IResultStore Store { get; }
    public RunRecord Run { get; }
    public bool Saved { get; }

    public void RecordTitle(string title, IReadOnlyList<Dust> dusts)
    {
        Run.TitlesRequested++;
        ParsedOk(title, out var rejected);
        if (rejected)
        {
            Run.TitlesRejected++;
            foreach (SetName set in Enum.GetValues<SetName>())
            {
                var members = _miner.SetMembers(set);
                Store.AppendFit(FitRecordFactory.Failed(title, Run.RunId, GroupId(members), "error", "title rejected", members.Length));
            }
            return;
        }

        var bySet = dusts.ToDictionary(dust => dust.SetName);
        foreach (SetName set in Enum.GetValues<SetName>())
        {
            var members = _miner.SetMembers(set);
            if (!bySet.TryGetValue(set, out var dust))
            {
                Store.AppendFit(FitRecordFactory.Failed(title, Run.RunId, GroupId(members), "tooFewPoints", "fewer than 3 finite points", members.Length));
                continue;
            }

            Store.AppendFit(FitRecordFactory.FromDust(dust, Run.RunId, GroupId(members), members.Length));
        }
    }

    public void Finish()
    {
        Run.FinishedAt = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
        Run.Status = "finished";
        Store.AppendRun(Run);
    }

    private void WriteGroups()
    {
        foreach (SetName set in Enum.GetValues<SetName>())
        {
            var members = _miner.SetMembers(set);
            var groupId = GroupId(members);
            if (!_writtenGroups.Add(groupId + "\n" + set))
                continue;
            Store.AppendGroup(new GroupRecord
            {
                GroupId = groupId,
                DatasetId = Run.DatasetId,
                N = members.Length,
                MemberIds = members.Select(subject => subject.Id).ToArray(),
                Declared = new GroupDeclaration
                {
                    Name = set.ToString(),
                    Rule = RuleFor(set),
                    Source = "builtin",
                    RunId = Run.RunId,
                    At = Run.CreatedAt,
                    Visits = [0, 1]
                }
            });
        }
    }

    private string GroupId(Subject[] members)
        => StoreIds.GroupId(Run.DatasetId, members.Select(subject => subject.Id));

    private static void ParsedOk(string title, out bool rejected)
    {
        try
        {
            _ = TitleGrammar.TitleLanguage.Parse(title);
            rejected = false;
        }
        catch (TitleGrammar.ParseError)
        {
            rejected = true;
        }
    }

    private static string RuleFor(SetName set) => set switch
    {
        SetName.Zeta => "TPS or CAC fell",
        SetName.Gamma => "not Zeta, and CAC 0 at both visits",
        SetName.Eta => "not Zeta, not Gamma, and CAC increase > 10",
        SetName.Theta => "not Zeta, not Gamma, and CAC increase <= 10",
        SetName.Alpha => "not Zeta",
        SetName.Beta => "Theta or Eta",
        SetName.BetaUZeta => "Beta union Zeta",
        _ => "all subjects"
    };

    private static DatasetFileRecord[] DatasetFiles(GoldMiner miner)
    {
        var files = new List<DatasetFileRecord>
        {
            new()
            {
                Name = Path.GetFileName(miner.QuantPath),
                Sha256 = StoreIds.FileSha256(miner.QuantPath),
                Rows = miner.Omega.Length
            }
        };
        if (!string.IsNullOrWhiteSpace(miner.QangioPath) && File.Exists(miner.QangioPath))
        {
            files.Add(new DatasetFileRecord
            {
                Name = Path.GetFileName(miner.QangioPath),
                Sha256 = StoreIds.FileSha256(miner.QangioPath),
                Rows = Math.Max(0, File.ReadAllLines(miner.QangioPath).Length - 1)
            });
        }

        return files.ToArray();
    }
}
