using DataMiner;
using DataMiner.Store;

namespace MineReports;

/// <summary>
/// One GoldMiner and the console's name-queue worker, plus a pump that keeps every dust
/// (not only the interesting ones) so the page can draw while mining continues.
/// </summary>
public sealed class BackgroundMinerSession : IDisposable
{
    private readonly object _gate = new();
    private readonly List<Dust> _dusts = [];
    private readonly GoldMiner _miner;
    private IResultStore? _store;
    private RegressionNamesProcessor? _names;
    private CancellationTokenSource? _dustCts;
    private Task? _dustPump;
    private long _titlesFinished;
    private long _dropped;
    private bool _running;

    public BackgroundMinerSession(string quantPath, string qangioPath, int maxTitles = 20000, string? storePath = null)
    {
        if (maxTitles < 1)
            throw new ArgumentOutOfRangeException(nameof(maxTitles));
        MaxTitles = maxTitles;
        _miner = new GoldMiner(quantPath, qangioPath);
        StorePath = string.IsNullOrWhiteSpace(storePath)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".keto-cta", "store")
            : storePath;
    }

    public string StorePath { get; }

    public int MaxTitles { get; }

    public bool IsRunning
    {
        get { lock (_gate) return _running; }
    }

    private IReadOnlyList<PresetSummary>? _presets;

    public IReadOnlyList<PresetSummary> PresetSummaries()
    {
        if (_presets is not null)
            return _presets;

        var rows = new List<PresetSummary>();
        foreach (var name in MineRegressionsWithGold.PresetNames)
        {
            var count = new MineRegressionsWithGold(_miner).TitlesFor(name).Length;
            var allowed = count <= MaxTitles;
            var reason = allowed
                ? null
                : $"{count:N0} titles is over Mining:MaxTitles ({MaxTitles:N0}) in appsettings.json. Raise that setting, or run {name} from the console.";
            rows.Add(new PresetSummary(name, count, allowed, reason));
        }

        _presets = rows;
        return rows;
    }

    public ScatterResult Scatter(string title, string setName, double level = 0.95, bool logView = false, bool compactTicks = false)
    {
        var session = SnapshotDusts();
        var extra = FitComparison.ExtraParameters(session, title, setName);
        var mark = extra > 0 ? FitComparison.Tuning(session).Mark(title) : null;
        return ScatterSeries.Build(_miner, title, setName, level, logView, compactTicks, extra, mark);
    }

    public ScatterSlopeReport ScatterSlopes(IReadOnlyList<(string Title, string Set)> series, double level = 0.95) =>
        ScatterSeries.Compare(_miner, series, level);

    public string Stacked(IReadOnlyDictionary<string, string?> query) =>
        StackedSeries.FromQuery(_miner, query, SnapshotDusts());

    public OffsetReportResult OffsetReport(string title, string set, string? axis, double? min, double? max) =>
        MineReports.OffsetReport.Build(
            _miner,
            title,
            set,
            axis,
            min ?? MineReports.OffsetReport.DefaultMinOffset,
            max ?? MineReports.OffsetReport.DefaultMaxOffset);

    public string[] PresetTitles(string name)
    {
        var titles = new MineRegressionsWithGold(_miner).TitlesFor(name);
        if (titles.Length > MaxTitles)
            throw new ArgumentException(
                $"{titles.Length:N0} titles is over Mining:MaxTitles ({MaxTitles:N0}) in appsettings.json. Raise that setting, or run {name} from the console.");
        return titles;
    }

    public int Enqueue(IReadOnlyList<string> titles)
    {
        var clean = titles
            .Select(title => title.Trim())
            .Where(title => title.Length > 0)
            .ToArray();
        if (clean.Length == 0)
            throw new ArgumentException("Paste at least one regression title.");

        var queued = _miner.RegressionNameQueue.Count;
        if (clean.Length > MaxTitles || queued + clean.Length > MaxTitles)
            throw new ArgumentException(
                $"That would put {queued + clean.Length} titles in the queue. Mining:MaxTitles in appsettings.json is {MaxTitles}. Raise that value to enqueue more at once.");

        foreach (var title in clean)
            _miner.RegressionNameQueue.Enqueue(title);
        return clean.Length;
    }

    public void Start(string? purpose = null, bool save = false)
    {
        lock (_gate)
        {
            if (_running)
                return;

            if (save && string.IsNullOrWhiteSpace(purpose))
                throw new ArgumentException("A purpose is required when a run is saved to the mining store.");

            IResultStore store = save ? new JsonLinesResultStore(StorePath) : new MemoryResultStore();
            _miner.ActiveRun = new MiningRun(_miner, store, purpose, app: "goldmine", saved: save);
            _store = store;

            // A large batch size skips the processor's periodic CSV flush. The web session
            // keeps dusts in memory and does not want processed_strings.csv in the project folder.
            _names = new RegressionNamesProcessor(_miner, _miner.RegressionNameQueue, batchSize: int.MaxValue);
            _dustCts = new CancellationTokenSource();
            _dustPump = Task.Run(() => PumpDusts(_dustCts.Token));
            _running = true;
        }
    }

    public void Stop()
    {
        RegressionNamesProcessor? names;
        CancellationTokenSource? dustCts;
        Task? dustPump;
        lock (_gate)
        {
            if (!_running)
                return;
            names = _names;
            dustCts = _dustCts;
            dustPump = _dustPump;
            _names = null;
            _dustCts = null;
            _dustPump = null;
            _running = false;
        }

        names?.Stop(writeReport: false);
        _miner.ActiveRun?.Finish();
        _miner.ActiveRun = null;
        dustCts?.Cancel();
        try
        {
            dustPump?.Wait();
        }
        catch (AggregateException)
        {
            // The pump treats cancellation as a normal exit.
        }

        dustCts?.Dispose();
        lock (_gate)
        {
            _titlesFinished += names?.Completed ?? 0;
            _dropped += names?.DroppedBecauseQueueFull ?? 0;
        }
    }

    /// <summary>
    /// Stops the workers and waits for the current batch to finish, then drops stored dusts.
    /// A running batch cannot refill the list after this returns.
    /// </summary>
    public void Clear()
    {
        Stop();
        lock (_gate)
        {
            _dusts.Clear();
            _titlesFinished = 0;
            _dropped = 0;
        }

        _miner.Clear();
    }

    public IReadOnlyList<RunRecord> Runs()
    {
        var saved = new JsonLinesResultStore(StorePath).ReadRuns();
        var current = _store?.ReadRuns() ?? [];
        return saved.Concat(current).GroupBy(run => run.RunId).Select(group => group.Last()).ToArray();
    }

    public IReadOnlyList<FitRecord> FitsForRun(string runId)
    {
        var saved = new JsonLinesResultStore(StorePath).FitsForRun(runId);
        if (saved.Count > 0)
            return saved;
        return _store?.FitsForRun(runId) ?? [];
    }

    public IReadOnlyList<SavedFitDisplay> RecomputedFitsForRun(string runId)
    {
        var disk = new JsonLinesResultStore(StorePath);
        if (disk.FitsForRun(runId).Count > 0)
            return SavedFitRecompute.ForRun(_miner, disk, runId);
        if (_store is not null)
            return SavedFitRecompute.ForRun(_miner, _store, runId);
        return [];
    }

    public IReadOnlyList<FitRecord> FitsForTitle(string title)
    {
        var titleId = StoreIds.TitleId(title);
        var saved = new JsonLinesResultStore(StorePath).FitsForTitle(titleId);
        if (saved.Count > 0)
            return saved;
        return _store?.FitsForTitle(titleId) ?? [];
    }

    public MinerStatus Status()
    {
        long done;
        long dropped;
        int stored;
        bool running;
        lock (_gate)
        {
            done = _titlesFinished + (_names?.Completed ?? 0);
            dropped = _dropped + (_names?.DroppedBecauseQueueFull ?? 0);
            stored = _dusts.Count;
            running = _running;
        }

        var warning = dropped > 0
            ? $"{dropped} titles were skipped because the dust queue was already over 40,000. Those results were not stored."
            : null;
        return new MinerStatus(running, _miner.RegressionNameQueue.Count, done, stored, dropped, MaxTitles, warning);
    }

    public DustQueryResponse Query(string? search, int limit, double? maxP, IReadOnlyCollection<string>? sets)
    {
        List<Dust> snapshot;
        int stored;
        lock (_gate)
        {
            snapshot = _dusts.ToList();
            stored = snapshot.Count;
        }

        var compared = FitComparison.Annotate(snapshot);
        var views = compared.Select(ToView).ToList();
        var matched = DustQueryFilter.Apply(views, search, int.MaxValue, maxP, sets, v => v.Title, v => v.Set, v => v.P);
        var shown = DustQueryFilter.Apply(views, search, limit, maxP, sets, v => v.Title, v => v.Set, v => v.P);
        var summary = Log10PHistogram.Summarize(shown.Select(row => row.P ?? double.NaN));
        var setsRows = Log10PHistogram.SummarizeBySet(shown.Select(row => (row.Set, row.P ?? double.NaN)))
            .Select(set => new SetHistogramRow(
                set.Name,
                set.Summary.Counts.Sum() + set.Summary.Overflow + set.Summary.Perfect + set.Summary.Invalid,
                set.Summary.Counts,
                set.Summary.Decades,
                set.Summary.Overflow,
                set.Summary.Perfect,
                set.Summary.Invalid,
                set.Summary.NegLog10Descending))
            .ToList();
        var qValid = compared.Count == 0 ? 0 : compared[0].QValidCount;

        return new DustQueryResponse(
            stored,
            matched.Count,
            shown.Count,
            summary.Perfect,
            summary.Invalid,
            summary.Overflow,
            summary.BinWidth,
            summary.AxisMax,
            summary.Counts,
            summary.NegLog10Descending,
            setsRows,
            shown.Select(ToRow).ToList(),
            qValid);
    }

    public IReadOnlyList<ComparedFit> ComparedSession() => FitComparison.Annotate(SnapshotDusts());

    private List<Dust> SnapshotDusts()
    {
        lock (_gate)
            return _dusts.ToList();
    }

    public void Dispose() => Stop();

    private void PumpDusts(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (!DrainOnce())
            {
                try
                {
                    Task.Delay(40, token).Wait(token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        DrainOnce();
    }

    private bool DrainOnce()
    {
        var any = false;
        while (_miner.DustQueue.TryDequeue(out var dust))
        {
            lock (_gate)
                _dusts.Add(dust);
            any = true;
        }

        return any;
    }

    private static DustView ToView(ComparedFit row)
    {
        var dust = row.Dust;
        var p = dust.PValue;
        double? finiteP = double.IsFinite(p) ? p : null;
        double? score = finiteP is > 0 and <= 1 ? -Math.Log10(finiteP.Value) : null;
        return new DustView(
            dust.RegressionName,
            dust.SetName.ToString(),
            (int)dust.N,
            double.IsFinite(dust.Slope) ? dust.Slope : null,
            double.IsFinite(dust.RSquared) ? dust.RSquared : null,
            finiteP,
            score,
            row);
    }

    private static DustRow ToRow(DustView view)
    {
        var row = view.Compared;
        return new DustRow(
            view.Title,
            view.Set,
            view.N,
            view.Slope,
            view.RSquared,
            view.P,
            view.NegLog10,
            row.Aicc,
            row.DeltaAicc,
            row.Bic,
            row.Q,
            row.LogLikelihood,
            row.ExtraParameters,
            row.K,
            row.KMark,
            row.GroupLetter,
            row.DeltaTooltip,
            row.GroupId,
            row.Dependent,
            row.Regressor);
    }
}

public sealed record PresetSummary(string Name, int Count, bool Allowed, string? Reason);

public sealed record MinerStatus(
    bool Running,
    int TitlesQueued,
    long TitlesDone,
    int Dusts,
    long Dropped,
    int MaxTitles,
    string? Warning);

public sealed record DustView(
    string Title,
    string Set,
    int N,
    double? Slope,
    double? RSquared,
    double? P,
    double? NegLog10,
    ComparedFit Compared);

public sealed record DustRow(
    string Title,
    string Set,
    int N,
    double? Slope,
    double? RSquared,
    double? P,
    double? NegLog10,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double Aicc,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double DeltaAicc,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double Bic,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double Q,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(FitStatJsonConverter))]
    double LogLikelihood,
    int ExtraParameters,
    int K,
    string? KMark,
    string? GroupLetter,
    string DeltaTooltip,
    string GroupId,
    string Dependent,
    string Regressor);

public sealed record SetHistogramRow(
    string Name,
    int Dusts,
    IReadOnlyList<int> Bins,
    IReadOnlyList<int> Decades,
    int Overflow,
    int Perfect,
    int Invalid,
    IReadOnlyList<double> Curve);

public sealed record DustQueryResponse(
    int Stored,
    int Matched,
    int Shown,
    int Perfect,
    int Invalid,
    int Overflow,
    double BinWidth,
    double AxisMax,
    IReadOnlyList<int> Bins,
    IReadOnlyList<double> Curve,
    IReadOnlyList<SetHistogramRow> Sets,
    IReadOnlyList<DustRow> Dusts,
    int QValidCount);
