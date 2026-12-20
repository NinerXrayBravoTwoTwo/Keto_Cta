using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Keto_Cta;

/// <summary>
/// One measured variable. The short name defaults from the CSV header stem
/// and an alias replaces that default when the stem is long
/// (V1_Total_Plaque_Score needs the alias Tps; V1_CAC defaults to Cac).
/// </summary>
public sealed record VariableDefinition(
    string Name,
    string HeaderStem,
    string? Alias,
    string Type,
    string Unit,
    string Description);

/// <summary>
/// Embedded list of variables used to map CSV header stems onto short names.
/// A new column needs one dictionary line and no extra C# mapping.
/// </summary>
public sealed class DataDictionary
{
    public const string ResourceName = "Keto_Cta.DataDictionary.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Dictionary<string, VariableDefinition> _byStem;
    private readonly Dictionary<string, VariableDefinition> _byName;

    private DataDictionary(IReadOnlyList<VariableDefinition> variables)
    {
        Variables = variables;
        _byStem = new Dictionary<string, VariableDefinition>(StringComparer.OrdinalIgnoreCase);
        _byName = new Dictionary<string, VariableDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var variable in variables)
        {
            if (!_byStem.TryAdd(variable.HeaderStem, variable))
                throw new InvalidDataException($"Data dictionary repeats header stem '{variable.HeaderStem}'.");
            if (!_byName.TryAdd(variable.Name, variable))
                throw new InvalidDataException($"Data dictionary repeats variable name '{variable.Name}'.");
        }
    }

    public static DataDictionary Current { get; } = LoadEmbedded();

    public IReadOnlyList<VariableDefinition> Variables { get; }

    public VariableDefinition? FindByHeaderStem(string stem) =>
        _byStem.TryGetValue(stem, out var variable) ? variable : null;

    public VariableDefinition? FindByName(string name) =>
        _byName.TryGetValue(name, out var variable) ? variable : null;

    /// <summary>
    /// Default short name from a header stem. Underscores are dropped and each
    /// part is Pascal-cased. An all-caps part such as CAC becomes Cac.
    /// </summary>
    public static string DefaultNameFromStem(string stem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stem);

        var parts = stem.Split('_', StringSplitOptions.RemoveEmptyEntries);
        var builder = new StringBuilder();
        foreach (var part in parts)
        {
            if (part.Length == 0)
                continue;

            if (part.All(char.IsUpper) && part.Length > 1)
            {
                builder.Append(char.ToUpperInvariant(part[0]));
                builder.Append(part[1..].ToLowerInvariant());
            }
            else
            {
                builder.Append(char.ToUpperInvariant(part[0]));
                if (part.Length > 1)
                    builder.Append(part[1..]);
            }
        }

        return builder.ToString();
    }

    public static DataDictionary LoadEmbedded()
    {
        var assembly = typeof(DataDictionary).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded data dictionary '{ResourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static DataDictionary Parse(string json)
    {
        var document = JsonSerializer.Deserialize<DictionaryDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Data dictionary JSON is empty.");
        if (document.Variables is null || document.Variables.Count == 0)
            throw new InvalidDataException("Data dictionary JSON has no variables.");

        var variables = new List<VariableDefinition>(document.Variables.Count);
        foreach (var row in document.Variables)
        {
            if (string.IsNullOrWhiteSpace(row.HeaderStem))
                throw new InvalidDataException("Data dictionary variable is missing headerStem.");

            var alias = string.IsNullOrWhiteSpace(row.Alias) ? null : row.Alias.Trim();
            var name = alias ?? DefaultNameFromStem(row.HeaderStem);
            variables.Add(new VariableDefinition(
                name,
                row.HeaderStem.Trim(),
                alias,
                string.IsNullOrWhiteSpace(row.Type) ? "number" : row.Type.Trim(),
                row.Unit?.Trim() ?? "",
                row.Description?.Trim() ?? ""));
        }

        return new DataDictionary(variables);
    }

    private sealed class DictionaryDocument
    {
        [JsonPropertyName("variables")]
        public List<DictionaryRow>? Variables { get; set; }
    }

    private sealed class DictionaryRow
    {
        public string? HeaderStem { get; set; }
        public string? Alias { get; set; }
        public string? Type { get; set; }
        public string? Unit { get; set; }
        public string? Description { get; set; }
    }
}
