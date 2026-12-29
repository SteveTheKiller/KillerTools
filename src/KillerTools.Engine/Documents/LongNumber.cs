using System.Text.Json;
using System.Text.Json.Serialization;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace KillerTools.Engine.Documents;

/// <summary>A whole number too long for 64 bits, such as some IDs. It keeps its digits, where a floating point number would lose the last ones.</summary>
[JsonConverter(typeof(JsonWriter))]
internal sealed record LongNumber(string Digits) : IYamlConvertible
{
    /// <summary>The number in the text, or null when the text isn't a whole number or 64 bits hold it.</summary>
    internal static LongNumber? Read(string text)
    {
        var digits = text.AsSpan().TrimStart("+-");
        if (digits.Length < 19 || text.Length - digits.Length > 1 || digits.ContainsAnyExceptInRange('0', '9')) return null;
        digits = digits.TrimStart('0');
        var number = (text[0] == '-' ? "-" : "") + digits.ToString();
        return digits.Length < 19 || long.TryParse(number, out _) ? null : new(number);
    }

    public override string ToString() => Digits;

    void IYamlConvertible.Read(IParser parser, Type expectedType, ObjectDeserializer nestedObjectDeserializer) => throw new NotSupportedException();
    void IYamlConvertible.Write(IEmitter emitter, ObjectSerializer nestedObjectSerializer) =>
        emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, Digits, ScalarStyle.Plain, true, false));

    private sealed class JsonWriter : JsonConverter<LongNumber>
    {
        public override LongNumber Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, LongNumber value, JsonSerializerOptions options) => writer.WriteRawValue(value.Digits);
    }
}
