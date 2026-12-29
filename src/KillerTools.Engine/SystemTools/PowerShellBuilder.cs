using System.Reflection;
using System.Text.Json;

namespace KillerTools.Engine.SystemTools;

public sealed record PowerShellCmdletSummary(string Cmdlet, string Module, string Category, string Description, bool RequiresAdmin);
public sealed record PowerShellCommand(string Command, bool RequiresAdmin);

public static class PowerShellBuilder
{
    private static readonly JsonElement[] Cmdlets = Load();

    public static IReadOnlyList<PowerShellCmdletSummary> Search(string query, int limit = 10)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        if (limit is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(limit));
        var normalized = query.Trim();
        return Cmdlets
            .Where(item => SearchText(item).Contains(normalized, StringComparison.OrdinalIgnoreCase))
            .Take(limit)
            .Select(item => new PowerShellCmdletSummary(
                item.GetProperty("cmdlet").GetString()!,
                item.GetProperty("module").GetString()!,
                item.GetProperty("category").GetString()!,
                item.GetProperty("description").GetString()!,
                item.GetProperty("requiresAdmin").GetBoolean()))
            .ToArray();
    }

    public static JsonElement Get(string cmdlet) => Find(cmdlet).Clone();

    public static PowerShellCommand Build(string cmdlet, JsonElement parameters)
    {
        var item = Find(cmdlet);
        var supplied = parameters.EnumerateObject().ToArray();
        if (supplied.Length > 20) throw new InvalidOperationException("Too many parameters");
        var known = item.GetProperty("parameters").EnumerateArray().ToArray();
        if (supplied.Any(value => !known.Any(parameter => parameter.GetProperty("name").GetString()!.Equals(value.Name, StringComparison.OrdinalIgnoreCase))))
            throw new InvalidOperationException("Unknown parameter");

        var parts = new List<string> { item.GetProperty("cmdlet").GetString()! };
        foreach (var parameter in known)
        {
            var name = parameter.GetProperty("name").GetString()!;
            var matches = supplied.Where(value => value.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0) continue;
            var value = matches[0].Value;
            if (value.ValueKind == JsonValueKind.String && value.GetString() == "") continue;
            var type = parameter.GetProperty("type").GetString();
            if (type == "switch")
            {
                if (value.ValueKind == JsonValueKind.False) continue;
                if (value.ValueKind != JsonValueKind.True) throw new InvalidOperationException($"-{name} is a switch. Set it to true or false");
                parts.Add($"-{name}");
                continue;
            }
            if (type == "bool")
            {
                if (!bool.TryParse(value.ToString().Trim().TrimStart('$'), out var chosen)) throw new InvalidOperationException(Takes(name, type, parameter));
                parts.Add($"-{name} {(chosen ? "$true" : "$false")}");
                continue;
            }
            if (value.ValueKind != JsonValueKind.String) throw new InvalidOperationException(Takes(name, type, parameter));
            var text = value.GetString()!.Trim();
            if (text.Length == 0) continue;
            parts.Add(type switch
            {
                "int" when !System.Text.RegularExpressions.Regex.IsMatch(text, "^-?\\d+$") => throw new InvalidOperationException($"-{name} requires an integer"),
                "int" => $"-{name} {text}",
                "scriptblock" => $"-{name} {{ {text} }}",
                "expression" => text[0] is '(' or '$' ? $"-{name} {text}" : $"-{name} ({text})",
                "string[]" => BuildArray(name, text),
                _ => $"-{name} {Quote(text)}",
            });
        }
        var command = string.Join(' ', parts);
        if (command.Length > 4096) throw new InvalidOperationException("Generated command is too long");
        return new PowerShellCommand(command, item.GetProperty("requiresAdmin").GetBoolean());
    }

    // The catalog's own description names the accepted values where a parameter has a fixed set of them.
    private static string Takes(string name, string? type, JsonElement parameter)
    {
        var kind = type switch { "int" => "a whole number, written as text", "scriptblock" => "a script block, written as text", "string[]" => "text, with commas between items", "bool" => "$true or $false", "expression" => "a PowerShell expression in parentheses, written as text", _ => "text" };
        var example = parameter.TryGetProperty("placeholder", out var placeholder) && placeholder.GetString() is { Length: > 0 } sample ? $", such as {sample}" : "";
        return $"-{name} takes {kind}{example}. {parameter.GetProperty("description").GetString()}";
    }

    private static string BuildArray(string name, string value)
    {
        var items = value.Split(',').Select(item => item.Trim()).Where(item => item.Length > 0).ToArray();
        if (items.Length > 20) throw new InvalidOperationException($"-{name} has too many items");
        return $"-{name} {string.Join(',', items.Select(Quote))}";
    }

    // PowerShell treats U+2018 through U+201B as single quotes too, so each one is doubled like ASCII '.
    private static string Quote(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length + 2).Append('\'');
        foreach (var character in value)
        {
            builder.Append(character);
            if (character is '\'' or '‘' or '’' or '‚' or '‛') builder.Append(character);
        }
        return builder.Append('\'').ToString();
    }
    private static string SearchText(JsonElement item) => $"{item.GetProperty("cmdlet").GetString()} {item.GetProperty("description").GetString()} {item.GetProperty("module").GetString()}";
    private static JsonElement Find(string cmdlet) => Cmdlets.FirstOrDefault(item => item.GetProperty("cmdlet").GetString()!.Equals(cmdlet, StringComparison.OrdinalIgnoreCase)).ValueKind == JsonValueKind.Undefined
        ? throw new KeyNotFoundException("Unknown cmdlet")
        : Cmdlets.First(item => item.GetProperty("cmdlet").GetString()!.Equals(cmdlet, StringComparison.OrdinalIgnoreCase));

    private static JsonElement[] Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KillerTools.Engine.Data.powershell-cmdlets.json") ?? throw new InvalidOperationException("PowerShell catalog is missing.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateArray().Select(item => item.Clone()).ToArray();
    }
}
