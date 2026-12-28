using KillerTools.Engine.Reference;

namespace KillerTools.Engine.Network;

/// <param name="Prefix">The first three bytes.</param>
/// <param name="Details">The registered maker, or null when there is none.</param>
/// <param name="Note">Why no maker can be found, when the address is one the device gave itself.</param>
public sealed record MacVendorResult(string Prefix, string? Details, string? Note = null);

public static class MacVendorLookup
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Catalog = new(() =>
        EmbeddedCatalog.DeserializeBrotliBase64<Dictionary<string, string>>(
            "KillerTools.Engine.Data.oui-data.br64"));

    public static MacVendorResult Lookup(string macAddress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(macAddress);
        if (macAddress.Length is < 6 or > 24
            || macAddress.Any(character => !Uri.IsHexDigit(character) && character is not '.' and not ':' and not '-'))
        {
            throw new FormatException("Invalid MAC address");
        }

        string cleaned = new(macAddress
            .Where(character => character is not '.' and not ':' and not '-')
            .Select(char.ToUpperInvariant)
            .ToArray());
        if (cleaned.Length is < 6 or > 12 || cleaned.Length % 2 != 0)
        {
            throw new FormatException("Invalid MAC address");
        }

        string prefix = cleaned[..6];
        string? details = Catalog.Value.GetValueOrDefault(prefix);
        return new MacVendorResult(prefix, details, details is null && IsPrivate(prefix) ? PrivateNote : null);
    }

    private const string PrivateNote = "This is a private address. The device or its software made it up, so it has no registered maker. "
        + "Phones and computers use random ones like it for Wi-Fi, and virtual machines have them too.";

    // The first byte's second lowest bit says that the address isn't from a maker, and its lowest that it means a group.
    private static bool IsPrivate(string prefix) => (Convert.ToByte(prefix[..2], 16) & 0b11) == 0b10;
}
