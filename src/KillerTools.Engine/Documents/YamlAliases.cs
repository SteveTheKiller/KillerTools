using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace KillerTools.Engine.Documents;

/// <summary>
/// Writes out what YAML names once and uses again: aliases such as *name, and merge keys such as &lt;&lt;: *name. A few
/// lines can name each other into billions of values, so everything merged and written out counts towards a limit.
/// </summary>
internal sealed class YamlAliases
{
    private const int MaximumNodes = 16_384;
    private const int MaximumCharacters = 262_144;
    private const int MaximumDepth = 64;

    private readonly Dictionary<string, Node> _anchors = new(StringComparer.Ordinal);
    private readonly List<ParsingEvent> _events = [];
    private int _merged;
    private int _characters;

    private abstract record Node;
    private sealed record Text(Scalar Event) : Node;
    private sealed record Sequence(SequenceStart Event, List<Node> Items) : Node;
    private sealed record Mapping(MappingStart Event, List<(Node Key, Node Value)> Pairs) : Node;

    private YamlAliases() { }

    /// <summary>True for an alias or a merge key.</summary>
    internal static bool IsUsedBy(ParsingEvent item) => item is AnchorAlias || IsMergeKey(item);

    /// <summary>The first document without anchors, aliases and merge keys. The caller has limited the length and depth of the text itself.</summary>
    internal static IParser Resolve(IParser parser)
    {
        var aliases = new YamlAliases();
        aliases._events.Add(parser.Consume<StreamStart>());
        aliases._events.Add(parser.Consume<DocumentStart>());
        aliases.Write(aliases.Read(parser), 0);
        aliases._events.Add(parser.Consume<DocumentEnd>());
        aliases._events.Add(new StreamEnd());
        return new EventList(aliases._events);
    }

    // In quotes, << is a key like any other.
    private static bool IsMergeKey(ParsingEvent item) => item is Scalar { Style: ScalarStyle.Plain, Value: "<<" } key && key.Tag.IsEmpty;

    private Node Read(IParser parser)
    {
        if (parser.TryConsume<AnchorAlias>(out var alias))
            return _anchors.TryGetValue(alias.Value.Value, out var known) ? known
                : throw new FormatException($"The YAML alias *{alias.Value.Value} has no anchor &{alias.Value.Value} before it.");
        var start = parser.Consume<NodeEvent>();
        Node node;
        if (start is SequenceStart sequence)
        {
            var items = new List<Node>();
            while (!parser.TryConsume<SequenceEnd>(out _)) items.Add(Read(parser));
            node = new Sequence(sequence, items);
        }
        else if (start is MappingStart mapping)
        {
            var pairs = new List<(Node Key, Node Value)>();
            while (!parser.TryConsume<MappingEnd>(out _)) pairs.Add((Read(parser), Read(parser)));
            node = new Mapping(mapping, Merge(pairs));
        }
        else node = new Text((Scalar)start);
        if (!start.Anchor.IsEmpty) _anchors[start.Anchor.Value] = node;
        return node;
    }

    // A key the mapping has itself wins over a merged one, and an earlier merged mapping over a later one.
    private List<(Node Key, Node Value)> Merge(List<(Node Key, Node Value)> pairs)
    {
        static bool IsMerge(Node key) => key is Text text && IsMergeKey(text.Event);
        if (!pairs.Any(pair => IsMerge(pair.Key))) return pairs;
        var names = pairs.Where(pair => !IsMerge(pair.Key)).Select(pair => pair.Key).OfType<Text>().Select(key => key.Event.Value).ToHashSet(StringComparer.Ordinal);
        var merged = new List<(Node Key, Node Value)>();
        foreach (var pair in pairs)
        {
            if (!IsMerge(pair.Key)) { merged.Add(pair); continue; }
            foreach (var source in pair.Value is Sequence list ? list.Items : [pair.Value])
            {
                if (source is not Mapping mapping) throw new FormatException("A YAML merge key (<<) takes a mapping or a list of mappings.");
                if ((_merged += mapping.Pairs.Count) > MaximumNodes) throw TooMuch();
                merged.AddRange(mapping.Pairs.Where(item => item.Key is not Text key || names.Add(key.Event.Value)));
            }
        }
        return merged;
    }

    private void Write(Node node, int depth)
    {
        if (_events.Count > MaximumNodes) throw TooMuch();
        if (depth > MaximumDepth) throw new FormatException("YAML nesting limit exceeded.");
        switch (node)
        {
            case Text { Event: var text }:
                if ((_characters += text.Value.Length) > MaximumCharacters) throw TooMuch();
                _events.Add(new Scalar(AnchorName.Empty, text.Tag, text.Value, text.Style, text.IsPlainImplicit, text.IsQuotedImplicit));
                break;
            case Sequence sequence:
                _events.Add(new SequenceStart(AnchorName.Empty, sequence.Event.Tag, sequence.Event.IsImplicit, sequence.Event.Style));
                foreach (var item in sequence.Items) Write(item, depth + 1);
                _events.Add(new SequenceEnd());
                break;
            case Mapping mapping:
                _events.Add(new MappingStart(AnchorName.Empty, mapping.Event.Tag, mapping.Event.IsImplicit, mapping.Event.Style));
                foreach (var (key, value) in mapping.Pairs)
                {
                    Write(key, depth + 1);
                    Write(value, depth + 1);
                }
                _events.Add(new MappingEnd());
                break;
        }
    }

    private static FormatException TooMuch() => new("YAML aliases expand to too much text.");

    private sealed class EventList(List<ParsingEvent> events) : IParser
    {
        private int _index = -1;
        public ParsingEvent? Current => _index >= 0 && _index < events.Count ? events[_index] : null;
        public bool MoveNext() => ++_index < events.Count;
    }
}
