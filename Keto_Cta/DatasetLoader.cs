using System.Globalization;
using System.Text.RegularExpressions;

namespace Keto_Cta;

/// <summary>
/// Header-based CSV loader. Columns are identified by visit prefix (V1_, V2_, ...)
/// and measure stem, then mapped through <see cref="DataDictionary"/> into the
/// subject's raw-value array. Column order is not assumed, and any number of
/// visits is accepted. Blank cells stay missing (NaN). Visit dates are never read.
/// </summary>
public static class DatasetLoader
{
    private static readonly Regex VisitColumn = new(
        @"^V([1-9][0-9]*)_(.+)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Cleerly measures required on every visit named in the header. A missing
    /// column is a header error; a blank cell is a missing value.
    /// </summary>
    public static readonly string[] RequiredVisitMeasures = ["Tps", "Cac", "Ncpv", "Tcpv", "Pav"];

    public static List<Subject> LoadSubjects(string path, IReadOnlyList<QAngio>? qAngioData = null)
    {
        using var reader = new StreamReader(path);
        return LoadSubjects(reader, qAngioData);
    }

    public static List<Subject> LoadSubjects(TextReader reader, IReadOnlyList<QAngio>? qAngioData = null)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var headerLine = reader.ReadLine();
        if (headerLine is null)
            throw new InvalidDataException("CSV file is empty; a header row is required.");

        var header = ParseHeader(headerLine, DataDictionary.Current);
        var subjects = new List<Subject>();
        var subjectIndex = 0;
        var fileLine = 1;

        while (reader.ReadLine() is { } line)
        {
            fileLine++;
            subjectIndex++;
            try
            {
                subjects.Add(ParseSubject(line, header, subjectIndex, fileLine, qAngioData));
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or InvalidDataException)
            {
                // Keep today's skip-the-row behavior so a bad row does not change
                // which subjects the real dataset produces. The message names the line.
                Console.WriteLine($"Skipping line {fileLine}: {ex.Message}");
            }
        }

        return subjects;
    }

    public static HeaderMap ParseHeader(string headerLine, DataDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(headerLine);
        ArgumentNullException.ThrowIfNull(dictionary);

        var cells = SplitCsvLine(headerLine);
        if (cells.Length == 0 || cells.All(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("CSV header row is empty.");

        var columns = new List<MappedColumn>();
        var seen = new HashSet<(int VisitNumber, string Name)>();
        var visitNumbers = new SortedSet<int>();

        for (var i = 0; i < cells.Length; i++)
        {
            var raw = cells[i].Trim();
            if (raw.Length == 0)
                continue;

            var match = VisitColumn.Match(raw);
            if (!match.Success)
                continue;

            var visitNumber = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var stem = match.Groups[2].Value;
            var variable = dictionary.FindByHeaderStem(stem)
                ?? throw new InvalidDataException(
                    $"CSV header column '{raw}' uses stem '{stem}', which is not in the data dictionary.");

            if (!seen.Add((visitNumber, variable.Name)))
                throw new InvalidDataException(
                    $"CSV header repeats {variable.Name} for visit V{visitNumber} (column '{raw}').");

            visitNumbers.Add(visitNumber);
            columns.Add(new MappedColumn(i, raw, visitNumber, variable));
        }

        if (visitNumbers.Count == 0)
            throw new InvalidDataException(
                "CSV header has no visit columns. Expected names such as V1_CAC and V2_CAC.");

        var expected = 1;
        foreach (var visitNumber in visitNumbers)
        {
            if (visitNumber != expected)
                throw new InvalidDataException(
                    $"CSV header visits must be contiguous starting at V1. Found V{visitNumber} while expecting V{expected}.");
            expected++;
        }

        foreach (var visitNumber in visitNumbers)
        {
            foreach (var measure in RequiredVisitMeasures)
            {
                if (!columns.Any(column => column.VisitNumber == visitNumber && column.Variable.Name == measure))
                    throw new InvalidDataException(
                        $"CSV header is missing {measure} for visit V{visitNumber}.");
            }
        }

        return new HeaderMap(cells.Length, visitNumbers.ToArray(), columns);
    }

    private static Subject ParseSubject(
        string line,
        HeaderMap header,
        int subjectIndex,
        int fileLine,
        IReadOnlyList<QAngio>? qAngioData)
    {
        var cells = SplitCsvLine(line);
        if (cells.Length < header.ColumnCount)
            throw new InvalidDataException(
                $"line {fileLine} has {cells.Length} columns; the header has {header.ColumnCount}.");

        var visitCount = header.VisitNumbers.Length;
        var values = SlotMap.Current.Allocate(visitCount);

        double qa1 = double.NaN;
        double qa2 = double.NaN;
        if (qAngioData != null)
        {
            var qa = qAngioData.FirstOrDefault(q => q.Id == subjectIndex);
            qa1 = qa?.QAngio1 ?? double.NaN;
            qa2 = qa?.QAngio2 ?? double.NaN;
        }

        foreach (var visitNumber in header.VisitNumbers)
        {
            var visit = visitNumber - 1;
            foreach (var measure in RequiredVisitMeasures)
            {
                var text = Cell(cells, header, visitNumber, measure);
                values[SlotMap.Current.Slot(measure, visit)] = ParseMeasure(text, fileLine, visitNumber, measure);
            }

            values[SlotMap.Current.Slot("Qangio", visit)] = ReadQangio(
                cells, header, visitNumber, fileLine, qAngioData is not null, qa1, qa2);
            values[SlotMap.Current.Slot("Heartflow", visit)] = ReadOptional(cells, header, visitNumber, fileLine, "Heartflow");
            values[SlotMap.Current.Slot("Years", visit)] = ReadYears(cells, header, visitNumber, fileLine);
        }

        var subject = Subject.Create(subjectIndex.ToString(CultureInfo.InvariantCulture), visitCount, values);
        if (!SetRules.IsIgnoredDataRow(subjectIndex))
            return subject;

        // Keep the row so later Ids stay aligned with CSV order, but exclude it
        // from Omega and every derived analysis set.
        return new Subject(subject.Id, subject.VisitCount, subject.Values, LeafSetName.Ignore);
    }

    /// <summary>
    /// QAngio is still a two-visit join when the join table is supplied. A CSV
    /// Qangio column is used when the join is absent. Later visits stay missing
    /// unless the CSV carries that column.
    /// </summary>
    private static double ReadQangio(
        string[] cells,
        HeaderMap header,
        int visitNumber,
        int fileLine,
        bool joinSupplied,
        double qa1,
        double qa2)
    {
        if (joinSupplied && visitNumber is 1 or 2)
            return visitNumber == 1 ? qa1 : qa2;

        return ReadOptional(cells, header, visitNumber, fileLine, "Qangio");
    }

    private static double ReadOptional(string[] cells, HeaderMap header, int visitNumber, int fileLine, string measure)
    {
        var column = header.Columns.FirstOrDefault(c => c.VisitNumber == visitNumber && c.Variable.Name == measure);
        if (column is null)
            return double.NaN;

        var text = cells[column.Index];
        if (string.IsNullOrWhiteSpace(text))
            return double.NaN;

        return ParseMeasure(text, fileLine, visitNumber, measure);
    }

    /// <summary>
    /// Years is a double, relative to the first visit, and is stored per subject.
    /// A Vn_Years column is used when present. Visit dates are never read.
    /// When the column is absent, visits V1 and V2 use the study guarantee
    /// (0 and 1 year) because that does not change any current result.
    /// Later visits stay missing.
    /// </summary>
    private static double ReadYears(string[] cells, HeaderMap header, int visitNumber, int fileLine)
    {
        var column = header.Columns.FirstOrDefault(c => c.VisitNumber == visitNumber && c.Variable.Name == "Years");
        if (column is null)
            return StudyYearsWhenIntervalColumnIsAbsent(visitNumber);

        var text = cells[column.Index];
        if (string.IsNullOrWhiteSpace(text))
            return double.NaN;

        return ParseNumber(text, fileLine, visitNumber, "Years");
    }

    private static double StudyYearsWhenIntervalColumnIsAbsent(int visitNumber) => visitNumber switch
    {
        1 => 0.0,
        2 => 1.0,
        _ => double.NaN
    };

    private static string Cell(string[] values, HeaderMap header, int visitNumber, string measure)
    {
        var column = header.Columns.First(c => c.VisitNumber == visitNumber && c.Variable.Name == measure);
        return values[column.Index];
    }

    private static double ParseMeasure(string text, int fileLine, int visitNumber, string measure)
    {
        if (string.IsNullOrWhiteSpace(text))
            return double.NaN;

        var definition = DataDictionary.Current.FindByName(measure);
        if (definition is not null && string.Equals(definition.Type, "integer", StringComparison.OrdinalIgnoreCase))
            return ParseInteger(text, fileLine, visitNumber, measure);

        return ParseNumber(text, fileLine, visitNumber, measure);
    }

    private static double ParseInteger(string text, int fileLine, int visitNumber, string measure)
    {
        try
        {
            // Same parse as the positional reader: current culture, integer text.
            return int.Parse(text);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new FormatException(
                $"line {fileLine}: visit V{visitNumber} {measure} value '{text}' is not an integer ({ex.Message}).",
                ex);
        }
    }

    private static double ParseNumber(string text, int fileLine, int visitNumber, string measure)
    {
        try
        {
            return double.Parse(text);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new FormatException(
                $"line {fileLine}: visit V{visitNumber} {measure} value '{text}' is not a number ({ex.Message}).",
                ex);
        }
    }

    /// <summary>
    /// Split on commas, matching the previous reader. Trailing CR is stripped so
    /// a leftover CR after a manual split cannot poison the last cell.
    /// </summary>
    public static string[] SplitCsvLine(string line)
    {
        if (line.Length > 0 && line[^1] == '\r')
            line = line[..^1];
        return line.Split(',');
    }
}

public sealed record MappedColumn(int Index, string Header, int VisitNumber, VariableDefinition Variable);

public sealed class HeaderMap
{
    public HeaderMap(int columnCount, int[] visitNumbers, IReadOnlyList<MappedColumn> columns)
    {
        ColumnCount = columnCount;
        VisitNumbers = visitNumbers;
        Columns = columns;
    }

    public int ColumnCount { get; }
    public int[] VisitNumbers { get; }
    public IReadOnlyList<MappedColumn> Columns { get; }
}
