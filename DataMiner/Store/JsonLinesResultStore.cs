using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DataMiner.Store;

/// <summary>
/// Local JSON Lines store. One record per line, appended. NaN and Infinity are written as null.
/// </summary>
public sealed class JsonLinesResultStore : IResultStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    private readonly string _directory;
    private readonly object _gate = new();

    public JsonLinesResultStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    public string DirectoryPath => _directory;

    public void AppendRun(RunRecord run) => Append("runs.jsonl", run);

    public void AppendGroup(GroupRecord group) => Append("groups.jsonl", group);

    public void AppendFit(FitRecord fit) => Append("fits.jsonl", fit);

    public IReadOnlyList<RunRecord> ReadRuns() => Read<RunRecord>("runs.jsonl");

    public IReadOnlyList<GroupRecord> ReadGroups() => Read<GroupRecord>("groups.jsonl");

    public IReadOnlyList<FitRecord> ReadFits() => Read<FitRecord>("fits.jsonl");

    public IReadOnlyList<FitRecord> FitsForRun(string runId)
        => ReadFits().Where(fit => fit.RunId == runId).ToArray();

    public IReadOnlyList<FitRecord> FitsForTitle(string titleId)
        => ReadFits().Where(fit => fit.TitleId == titleId).ToArray();

    private void Append<T>(string fileName, T record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var line = JsonSerializer.Serialize(record, JsonOptions);
        lock (_gate)
        {
            File.AppendAllText(Path.Combine(_directory, fileName), line + "\n", new UTF8Encoding(false));
        }
    }

    private IReadOnlyList<T> Read<T>(string fileName)
    {
        var path = Path.Combine(_directory, fileName);
        if (!File.Exists(path))
            return [];

        var rows = new List<T>();
        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var row = JsonSerializer.Deserialize<T>(line, JsonOptions);
            if (row is not null)
                rows.Add(row);
        }

        return rows;
    }
}
