using System.Globalization;
using System.Text.Json;

namespace KillerTools.Engine.Documents;

public static class JsonCsv
{
    private static readonly JsonSerializerOptions Compact = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Convert(JsonElement rows)
    {
        var items = rows.EnumerateArray().ToArray();
        var headers = new List<string>();
        foreach (var item in items)
        {
            foreach (var property in item.EnumerateObject())
            {
                if (!headers.Contains(property.Name, StringComparer.Ordinal))
                {
                    headers.Add(property.Name);
                }
            }
        }

        var lines = new List<string> { string.Join(',', headers.Select(header => Field(header, true))) };
        lines.AddRange(items.Select(item => string.Join(',', headers.Select(header =>
            item.TryGetProperty(header, out var value) ? Serialize(value) : string.Empty))));
        return string.Join('\n', lines);
    }

    private static string Serialize(JsonElement value)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.Null => "null",
            JsonValueKind.String => value.GetString()!,
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => value.GetRawText(),
            // A plain list reads best as one. Anything nested deeper stays the JSON it was.
            JsonValueKind.Array when value.EnumerateArray().All(item => item.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)) => string.Join(',', value.EnumerateArray().Select(Plain)),
            JsonValueKind.Array or JsonValueKind.Object => JsonSerializer.Serialize(value, Compact),
            _ => string.Empty,
        };
        return Field(text, value.ValueKind != JsonValueKind.Number);
    }

    // RFC 4180 quoting, plus a leading ' on text a spreadsheet would otherwise run as a formula.
    private static string Field(string text, bool guardFormula)
    {
        if (guardFormula && text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return text.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : text;
    }

    private static string Plain(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => string.Empty,
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => value.GetDouble().ToString("G15", CultureInfo.InvariantCulture),
        _ => string.Empty,
    };
}
