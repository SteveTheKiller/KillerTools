using System.Collections;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tomlyn;
using Tomlyn.Model;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.EventEmitters;

namespace KillerTools.Engine.Documents;

public static partial class StructuredTextConverter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        IndentCharacter = ' ',
        IndentSize = 2,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private static readonly IDeserializer YamlDeserializer = new DeserializerBuilder()
        .WithAttemptingUnquotedStringTypeDeserialization()
        .WithDuplicateKeyChecking()
        .WithNodeDeserializer(new BareWordReader(), where => where.OnTop())
        .WithNodeDeserializer(new NumberReader(), where => where.OnTop())
        .Build();
    private static readonly ISerializer YamlSerializer = new SerializerBuilder()
        .DisableAliases()
        .WithIndentedSequences()
        .WithQuotingNecessaryStrings()
        .WithEventEmitter(next => new QuotingEmitter(next))
        .WithNewLine("\n")
        .Build();

    // YAML 1.1 readers, such as Ansible and PyYAML, take these for true, false or null.
    private static readonly HashSet<string> Yaml11Words =
        new(["y", "n", "yes", "no", "on", "off", "true", "false", "null", "~"], StringComparer.OrdinalIgnoreCase);

    // They also count 12:30:45 in sixties, which makes it the number 45045.
    [GeneratedRegex(@"^[-+]?[0-9][0-9_]*(?::[0-5]?[0-9])+(?:\.[0-9_]*)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex ClockLike();

    // And they skip the _ in 1_000.
    [GeneratedRegex(@"^[-+]?\.?[0-9][0-9a-fA-FxXoO_.+-]*_[0-9a-fA-F_.+-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex UnderscoreNumber();

    private static bool IsMisreadByYaml11(string text) => Yaml11Words.Contains(text) || ClockLike().IsMatch(text) || UnderscoreNumber().IsMatch(text);

    // While YAML is formatted: the text above that had no quotes in it, which then gets none.
    // It is told apart by instance, because the same word can stand in the file both ways.
    [ThreadStatic] private static HashSet<object>? _bareWords;

    public static string JsonToYaml(string text) => ToYaml(StructuredJson.Parse(text));
    public static string JsonToToml(string text) => ToToml(StructuredJson.Parse(text));

    public static string YamlToJson(string text)
    {
        var value = ParseYaml(text) ?? throw new FormatException("YAML input is empty.");
        return ToJson(value);
    }

    public static string YamlToToml(string text)
    {
        var value = ParseYaml(text) ?? throw new FormatException("YAML input is empty.");
        return ToToml(value);
    }

    public static string TomlToJson(string text) => ToJson(ParseToml(text));
    public static string TomlToYaml(string text) => ToYaml(ParseToml(text));

    public static string FormatYaml(string text, int indentSize = 2, bool sortKeys = false)
    {
        if (indentSize is < 2 or > 9)throw new ArgumentOutOfRangeException(nameof(indentSize));
        _bareWords = new(ReferenceEqualityComparer.Instance);
        try
        {
            var value = ParseYaml(text);
            if (sortKeys) value = SortKeys(value);
            using var writer = new StringWriter { NewLine = "\n" };
            var settings = new EmitterSettings(indentSize, int.MaxValue, false, 1024, false, true, "\n", false);
            YamlSerializer.Serialize(new Emitter(writer, settings), value);
            return writer.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
        }
        finally { _bareWords = null; }
    }

    private static object? ParseYaml(string text)
    {
        if (text.Length > 16_384) throw new FormatException("YAML input exceeds 16,384 characters.");
        var parser = new Parser(new StringReader(text));
        var nodes = 0;
        var depth = 0;
        var aliases = false;
        while (parser.MoveNext())
        {
            if (++nodes > 16_384) throw new FormatException("YAML node limit exceeded.");
            // Formatted text would have copies where the names were.
            if (_bareWords is not null && parser.Current is YamlDotNet.Core.Events.AnchorAlias)
                throw new FormatException("YAML with aliases such as *name can be converted, but not formatted.");
            aliases |= _bareWords is null && YamlAliases.IsUsedBy(parser.Current!);
            if (parser.Current is YamlDotNet.Core.Events.MappingStart or YamlDotNet.Core.Events.SequenceStart)
            {
                if (++depth > 64) throw new FormatException("YAML nesting limit exceeded.");
            }
            else if (parser.Current is YamlDotNet.Core.Events.MappingEnd or YamlDotNet.Core.Events.SequenceEnd) depth--;
        }
        return Normalize(aliases ? YamlDeserializer.Deserialize<object>(YamlAliases.Resolve(new Parser(new StringReader(text)))) : YamlDeserializer.Deserialize<object>(text));
    }
    private static object ParseToml(string text) => Normalize(TomlSerializer.Deserialize<TomlTable>(text))!;
    private static string ToJson(object? value) => JsonSerializer.Serialize(WithoutInfinity(value), JsonOptions).Replace("\r\n", "\n", StringComparison.Ordinal);
    private static string ToYaml(object? value) => YamlSerializer.Serialize(value).Replace("\r\n", "\n", StringComparison.Ordinal);
    private static string ToToml(object? value) => TomlSerializer.Serialize(ToTomlValue(value)).Trim();

    // JSON has no infinity and no "not a number".
    private static object? WithoutInfinity(object? value) => value switch
    {
        double number when !double.IsFinite(number) => null,
        float number when !float.IsFinite(number) => null,
        Dictionary<string, object?> dictionary => dictionary.ToDictionary(item => item.Key, item => WithoutInfinity(item.Value), StringComparer.Ordinal),
        List<object?> list => list.Select(WithoutInfinity).ToList(),
        _ => value,
    };

    private static object? SortKeys(object? value) => value switch
    {
        Dictionary<string, object?> dictionary => dictionary.OrderBy(item => item.Key, StringComparer.Ordinal).ToDictionary(item => item.Key, item => SortKeys(item.Value), StringComparer.Ordinal),
        List<object?> list => list.Select(SortKeys).ToList(),
        _ => value,
    };

    private static object? Normalize(object? value) => value switch
    {
        // JSON has no date type, and serializing the object would write out its properties.
        TomlDateTime date => date.ToString(),
        TomlTable table => table.ToDictionary(entry => entry.Key, entry => Normalize(entry.Value), StringComparer.Ordinal),
        IDictionary dictionary => dictionary.Keys.Cast<object?>().ToDictionary(KeyText, key => Normalize(dictionary[key!]), StringComparer.Ordinal),
        IEnumerable sequence when value is not string => sequence.Cast<object?>().Select(Normalize).ToList(),
        _ => value,
    };

    private static string KeyText(object? key) => key is string or not IEnumerable
        ? key?.ToString() ?? string.Empty
        : throw new FormatException("YAML with a list or a mapping as a key can't be converted or formatted.");

    private static object? ToTomlValue(object? value) => value switch
    {
        LongNumber number => throw new FormatException($"TOML can't hold the number {number}, because its whole numbers have 64 bits."),
        Dictionary<string, object?> dictionary => ToTomlTable(dictionary),
        List<object?> list => ToTomlArray(list),
        _ => value,
    };

    private static TomlTable ToTomlTable(Dictionary<string, object?> dictionary)
    {
        var table = new TomlTable();
        foreach (var item in dictionary) table[item.Key] = ToTomlValue(item.Value)!;
        return table;
    }

    private static TomlArray ToTomlArray(IEnumerable<object?> values)
    {
        var array = new TomlArray();
        foreach (var value in values) array.Add(ToTomlValue(value)!);
        return array;
    }

    // YAML 1.2 has no _ in numbers, and a number longer than 64 bits keeps its digits.
    private sealed class NumberReader : INodeDeserializer
    {
        public bool Deserialize(IParser reader, Type expectedType, Func<IParser, Type, object?> nestedObjectDeserializer, out object? value, ObjectDeserializer rootDeserializer)
        {
            value = null;
            if (!reader.Accept<YamlDotNet.Core.Events.Scalar>(out var scalar) || scalar.Style != ScalarStyle.Plain || !scalar.Tag.IsEmpty) return false;
            value = LongNumber.Read(scalar.Value);
            if (value is null && UnderscoreNumber().IsMatch(scalar.Value))
            {
                value = new string(scalar.Value.AsSpan());
                _bareWords?.Add(value);
            }
            if (value is null) return false;
            reader.MoveNext();
            return true;
        }
    }

    // Notes the bare words that YAML 1.2 reads as text, and leaves everything else to the readers after it.
    private sealed class BareWordReader : INodeDeserializer
    {
        public bool Deserialize(IParser reader, Type expectedType, Func<IParser, Type, object?> nestedObjectDeserializer, out object? value, ObjectDeserializer rootDeserializer)
        {
            value = null;
            if (_bareWords is null || !reader.Accept<YamlDotNet.Core.Events.Scalar>(out var scalar) || scalar.Style != ScalarStyle.Plain || !scalar.Tag.IsEmpty
                || !IsMisreadByYaml11(scalar.Value) || scalar.Value is "~" or "true" or "True" or "TRUE" or "false" or "False" or "FALSE" or "null" or "Null" or "NULL")
                return false;
            reader.MoveNext();
            var word = new string(scalar.Value.AsSpan());
            _bareWords.Add(word);
            value = word;
            return true;
        }
    }

    // Some text reads back only from double quotes: a YAML block cannot hold these line breaks,
    // and YamlDotNet misreads a plain first key such as "a *b".
    private sealed class QuotingEmitter(IEventEmitter next) : ChainedEventEmitter(next)
    {
        private static readonly char[] LineBreaks = ['\r', '\u0085', '\u2028', '\u2029'];

        // One emitter serves every call on the serializer, so this is kept per thread.
        [ThreadStatic] private static bool _firstKey;

        public override void Emit(MappingStartEventInfo eventInfo, IEmitter emitter)
        {
            _firstKey = true;
            base.Emit(eventInfo, emitter);
        }

        public override void Emit(MappingEndEventInfo eventInfo, IEmitter emitter)
        {
            _firstKey = false;
            base.Emit(eventInfo, emitter);
        }

        public override void Emit(ScalarEventInfo eventInfo, IEmitter emitter)
        {
            if (eventInfo.Source.Value is string text && (text.IndexOfAny(LineBreaks) >= 0 || (_firstKey && IsMisreadAsKey(text))
                || (IsMisreadByYaml11(text) && _bareWords?.Contains(text) != true)))
                eventInfo.Style = ScalarStyle.DoubleQuoted;
            _firstKey = false;
            base.Emit(eventInfo, emitter);
        }

        // A space or tab before "*", with no further space or tab after it.
        private static bool IsMisreadAsKey(string text)
        {
            var lastSpace = text.AsSpan().LastIndexOfAny(' ', '\t');
            return lastSpace >= 0 && lastSpace + 1 < text.Length && text[lastSpace + 1] == '*';
        }
    }
}
