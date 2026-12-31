using System.Text.Json;
using System.Text.Json.Serialization;

namespace MineReports;

/// <summary>
/// Writes a library statistic as a JSON number when it is finite, and as
/// <c>"NaN"</c>, <c>"Infinity"</c> or <c>"-Infinity"</c> otherwise, so the
/// browser can tell an undefined value from a perfect-fit infinity.
/// </summary>
public sealed class FitStatJsonConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
            return reader.GetDouble();
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (text == "NaN") return double.NaN;
            if (text == "Infinity") return double.PositiveInfinity;
            if (text == "-Infinity") return double.NegativeInfinity;
        }

        if (reader.TokenType == JsonTokenType.Null)
            return double.NaN;

        throw new JsonException("A fit statistic must be a number or a named floating-point literal.");
    }

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
        if (double.IsFinite(value))
            writer.WriteNumberValue(value);
        else if (double.IsNaN(value))
            writer.WriteStringValue("NaN");
        else
            writer.WriteStringValue(double.IsPositiveInfinity(value) ? "Infinity" : "-Infinity");
    }
}

public static class FitStatText
{
    public static string Format(double value, int digits = 2)
    {
        if (double.IsNaN(value))
            return "NaN";
        if (double.IsPositiveInfinity(value))
            return "Infinity";
        if (double.IsNegativeInfinity(value))
            return "-Infinity";
        var abs = Math.Abs(value);
        if (abs != 0 && (abs < 1e-4 || abs >= 1e5))
            return value.ToString("0.###E+0", System.Globalization.CultureInfo.InvariantCulture);
        return value.ToString("F" + digits, System.Globalization.CultureInfo.InvariantCulture);
    }
}
