using System.Text;
using System.Text.Json;
using Keto_Cta;

namespace MineReports;

/// <summary>
/// Which leaf set a subject belongs to, for coloring. Ignore, Eta, Theta, Zeta
/// and Gamma come from <see cref="Subject.MemberSet"/>. That value is exactly
/// one leaf: ignored data rows are classified first, then the loader checks
/// Zeta, then Gamma, then Eta, then Theta.
/// <see cref="Priority"/> is that same order, so a later change that lets a
/// subject match more than one leaf still has one color. A name that is not one
/// of the five leaves (Beta, Alpha, Omega) is not a color.
/// </summary>
public static class LeafMembership
{
    public static readonly string[] Priority = ["Ignore", "Zeta", "Gamma", "Eta", "Theta"];

    public static string? Choose(IEnumerable<string?> memberships)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in memberships)
        {
            if (!string.IsNullOrEmpty(name))
                present.Add(name);
        }

        foreach (var name in Priority)
        {
            if (present.Contains(name))
                return name;
        }

        return null;
    }

    public static string? For(Subject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return Choose([subject.MemberSet.ToString()]);
    }

    public static IReadOnlyDictionary<string, string> ById(IEnumerable<Subject> subjects)
    {
        ArgumentNullException.ThrowIfNull(subjects);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var subject in subjects)
        {
            var name = For(subject);
            if (name is null || string.IsNullOrEmpty(subject.Id))
                continue;
            map[subject.Id] = name;
        }

        return map;
    }

    /// <summary>
    /// Copy stacked JSON and add <c>set</c> on each point that has an id.
    /// Numbers are copied raw so the rest of the document stays as <c>ToJson</c> wrote it.
    /// </summary>
    public static string AnnotatePoints(string json, IReadOnlyDictionary<string, string> setsById)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(setsById);
        using var document = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            Write(document.RootElement, writer, setsById);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Write(JsonElement element, Utf8JsonWriter writer, IReadOnlyDictionary<string, string> setsById)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                string? id = null;
                var isPoint = element.TryGetProperty("x", out _)
                              && element.TryGetProperty("y", out _)
                              && element.TryGetProperty("id", out _)
                              && !element.TryGetProperty("set", out _);
                foreach (var property in element.EnumerateObject())
                {
                    if (property.NameEquals("id") && property.Value.ValueKind == JsonValueKind.String)
                        id = property.Value.GetString();
                    writer.WritePropertyName(property.Name);
                    Write(property.Value, writer, setsById);
                }

                if (isPoint && !string.IsNullOrEmpty(id) && setsById.TryGetValue(id, out var set))
                    writer.WriteString("set", set);
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    Write(item, writer, setsById);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText());
                break;
            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;
            case JsonValueKind.Null:
                writer.WriteNullValue();
                break;
            default:
                writer.WriteRawValue(element.GetRawText());
                break;
        }
    }
}
