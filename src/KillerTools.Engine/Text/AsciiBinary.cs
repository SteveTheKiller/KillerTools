using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KillerTools.Engine.Text;

/// <summary>Text as the bits of its UTF-8 bytes. For ASCII letters that is one byte each, the ASCII code itself.</summary>
public static partial class AsciiBinary
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);

    public static string Encode(string text, string separator = " ")
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Join(separator, Encoding.UTF8.GetBytes(text).Select(value => Convert.ToString(value, 2).PadLeft(8, '0')));
    }

    public static string Decode(string binary)
    {
        ArgumentNullException.ThrowIfNull(binary);
        var clean = NonBinary().Replace(binary, string.Empty);
        if (clean.Length % 8 != 0)
        {
            throw new FormatException("Invalid binary string");
        }

        var bytes = new byte[clean.Length / 8];
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] = byte.Parse(clean.AsSpan(index * 8, 8), NumberStyles.BinaryNumber, CultureInfo.InvariantCulture);
        }
        // Bytes that are no UTF-8 are one letter each, as other tools write é.
        try { return StrictUtf8.GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
    }

    [GeneratedRegex("[^01]")]
    private static partial Regex NonBinary();
}
