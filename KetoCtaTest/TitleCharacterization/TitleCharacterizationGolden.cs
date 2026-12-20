using System.Globalization;
using System.Text;
using Keto_Cta;

namespace KetoCtaTest.TitleCharacterization;

internal static class TitleCharacterizationGolden
{
    public const string FormatId = "keto-cta-title-characterization-v1";

    public static void Write(
        string goldenPath,
        string catalogPath,
        GoldMinerSnapshot snapshot,
        IReadOnlyList<TitleCharacterizationCatalog.CatalogEntry> catalog,
        IReadOnlyList<TitleEvaluation> evaluations)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(goldenPath)!);
        File.WriteAllText(catalogPath, FormatCatalog(snapshot, catalog), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.WriteAllText(goldenPath, FormatGolden(snapshot, evaluations), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static GoldenDocument ReadGolden(string path)
    {
        var lines = File.ReadAllLines(path);
        var header = new Dictionary<string, string>(StringComparer.Ordinal);
        var evaluations = new List<TitleEvaluation>();
        TitleEvaluation? current = null;
        var points = new List<(string id, double x, double y)>();

        void Flush()
        {
            if (current == null) return;
            current.Points = points.ToArray();
            evaluations.Add(current);
            current = null;
            points = [];
        }

        foreach (var raw in lines)
        {
            if (raw.Length == 0) continue;
            if (raw.StartsWith('#'))
            {
                var body = raw[1..].Trim();
                var eq = body.IndexOf('=');
                if (eq > 0)
                    header[body[..eq].Trim()] = body[(eq + 1)..].Trim();
                continue;
            }

            var parts = raw.Split('\t');
            if (parts[0] == "EVAL")
            {
                Flush();
                current = new TitleEvaluation
                {
                    Title = Unescape(parts[1]),
                    Set = Enum.Parse<SetName>(parts[2]),
                    Status = parts[3],
                    ErrorType = parts.Length > 4 ? Unescape(parts[4]) : "",
                    ErrorMessage = parts.Length > 5 ? Unescape(parts[5]) : ""
                };
            }
            else if (parts[0] == "POINT")
            {
                points.Add((parts[1], ParseDouble(parts[2]), ParseDouble(parts[3])));
            }
            else
            {
                throw new InvalidDataException($"Unknown golden record '{parts[0]}'.");
            }
        }

        Flush();
        return new GoldenDocument(header, evaluations);
    }

    public static CatalogDocument ReadCatalog(string path)
    {
        var lines = File.ReadAllLines(path);
        var header = new Dictionary<string, string>(StringComparer.Ordinal);
        var entries = new List<TitleCharacterizationCatalog.CatalogEntry>();

        foreach (var raw in lines)
        {
            if (raw.Length == 0) continue;
            if (raw.StartsWith('#'))
            {
                var body = raw[1..].Trim();
                var eq = body.IndexOf('=');
                if (eq > 0)
                    header[body[..eq].Trim()] = body[(eq + 1)..].Trim();
                continue;
            }

            if (raw.StartsWith("source\t", StringComparison.Ordinal))
                continue;

            var parts = raw.Split('\t');
            entries.Add(new TitleCharacterizationCatalog.CatalogEntry(
                parts[0],
                Unescape(parts[1]),
                int.Parse(parts[2], CultureInfo.InvariantCulture),
                int.Parse(parts[3], CultureInfo.InvariantCulture),
                int.Parse(parts[4], CultureInfo.InvariantCulture),
                parts[5] == "1"));
        }

        return new CatalogDocument(header, entries);
    }

    public static bool SameValue(double recorded, double current)
    {
        if (double.IsNaN(recorded) && double.IsNaN(current))
            return true;

        return BitConverter.DoubleToInt64Bits(recorded) == BitConverter.DoubleToInt64Bits(current);
    }

    public static string FormatDouble(double value)
    {
        if (double.IsNaN(value)) return "NaN";
        if (double.IsPositiveInfinity(value)) return "Infinity";
        if (double.IsNegativeInfinity(value)) return "-Infinity";
        return value.ToString("G17", CultureInfo.InvariantCulture);
    }

    public static double ParseDouble(string text)
    {
        if (text == "NaN") return double.NaN;
        if (text == "Infinity") return double.PositiveInfinity;
        if (text == "-Infinity") return double.NegativeInfinity;
        return double.Parse(text, CultureInfo.InvariantCulture);
    }

    private static string FormatCatalog(
        GoldMinerSnapshot snapshot,
        IReadOnlyList<TitleCharacterizationCatalog.CatalogEntry> catalog)
    {
        var sb = new StringBuilder();
        WriteCommonHeader(sb, snapshot);
        sb.AppendLine("# catalog of recorded titles; first_record=1 means this title's values are in the golden file");
        sb.AppendLine("source\ttitle\tindex\tpreset_size\tstride\tfirst_record");
        foreach (var entry in catalog)
        {
            sb.Append(entry.Source).Append('\t')
                .Append(Escape(entry.Title)).Append('\t')
                .Append(entry.Index.ToString(CultureInfo.InvariantCulture)).Append('\t')
                .Append(entry.PresetSize.ToString(CultureInfo.InvariantCulture)).Append('\t')
                .Append(entry.Stride.ToString(CultureInfo.InvariantCulture)).Append('\t')
                .Append(entry.FirstRecord ? '1' : '0')
                .AppendLine();
        }

        return sb.ToString();
    }

    private static string FormatGolden(GoldMinerSnapshot snapshot, IReadOnlyList<TitleEvaluation> evaluations)
    {
        var sb = new StringBuilder();
        WriteCommonHeader(sb, snapshot);
        sb.AppendLine("# EVAL title set status errorType errorMessage");
        sb.AppendLine("# POINT id x y   (x and y use G17; NaN, Infinity, -Infinity, and signed zero are literal)");
        foreach (var evaluation in evaluations)
        {
            sb.Append("EVAL\t")
                .Append(Escape(evaluation.Title)).Append('\t')
                .Append(evaluation.Set).Append('\t')
                .Append(evaluation.Status).Append('\t')
                .Append(Escape(evaluation.ErrorType)).Append('\t')
                .Append(Escape(evaluation.ErrorMessage))
                .AppendLine();

            foreach (var (id, x, y) in evaluation.Points)
            {
                sb.Append("POINT\t")
                    .Append(id).Append('\t')
                    .Append(FormatDouble(x)).Append('\t')
                    .Append(FormatDouble(y))
                    .AppendLine();
            }
        }

        return sb.ToString();
    }

    private static void WriteCommonHeader(StringBuilder sb, GoldMinerSnapshot snapshot)
    {
        sb.AppendLine($"# format={FormatId}");
        sb.AppendLine($"# master={snapshot.MasterCommit}");
        sb.AppendLine($"# quant_sha256={snapshot.QuantSha256}");
        sb.AppendLine($"# qangio_sha256={snapshot.QangioSha256}");
        sb.AppendLine("# qangio_loaded=true");
        sb.AppendLine("# pipeline=CreateSelector; RankSelector.DataPoints if RankA/RankD; else set.Select(Selector)");
        sb.AppendLine("# nan_infinity=kept (AuDust drops them before the fit)");
        sb.AppendLine("# comparison=NaN equals NaN; otherwise exact IEEE-754 bits including signed zero");
        sb.AppendLine("# sets=Omega,Alpha,Beta,Zeta,Gamma,Eta,Theta,BetaUZeta");
    }

    private static string Escape(string value)
        => value.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");

    private static string Unescape(string value)
    {
        var sb = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                sb.Append(value[i + 1] switch
                {
                    't' => '\t',
                    'n' => '\n',
                    'r' => '\r',
                    '\\' => '\\',
                    var other => other
                });
                i++;
            }
            else
            {
                sb.Append(value[i]);
            }
        }

        return sb.ToString();
    }
}

internal sealed record GoldMinerSnapshot(
    string MasterCommit,
    string QuantSha256,
    string QangioSha256);

internal sealed record GoldenDocument(
    IReadOnlyDictionary<string, string> Header,
    IReadOnlyList<TitleEvaluation> Evaluations);

internal sealed record CatalogDocument(
    IReadOnlyDictionary<string, string> Header,
    IReadOnlyList<TitleCharacterizationCatalog.CatalogEntry> Entries);
