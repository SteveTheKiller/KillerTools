using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerTools.Engine.Network;

/// <summary>The address this computer has on the internet, as Cloudflare sees it. The place is a guess, and everything except the address can be missing.</summary>
public sealed record OwnIpAddress(string Address, int? Asn, string? Provider, string? City, string? Region, string? Country);

/// <summary>
/// Who an address belongs to, from the registry that gave it out. That is mostly an internet provider, not the person who uses it, and registries have no city.
/// Special names the kind of an address nobody owns, such as private. Country is a two-letter code, or the name in the owner's postal address where the registry has no code.
/// </summary>
public sealed record IpAddressOwner(string Address, string? Special, string? Owner, string? Network, string? Range, string? Country, string? Registry, string? Registered, string? Changed, string? AbuseEmail);

public static partial class IpAddressLookup
{
    private const string OwnAddress = "https://killertools.net/api/my-ip";
    private const int MaxRedirects = 3;
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };

    private static readonly (IPNetwork Block, string Kind)[] SpecialBlocks =
    [
        (IPNetwork.Parse("10.0.0.0/8"), "private"), (IPNetwork.Parse("172.16.0.0/12"), "private"), (IPNetwork.Parse("192.168.0.0/16"), "private"), (IPNetwork.Parse("fc00::/7"), "private"),
        (IPNetwork.Parse("100.64.0.0/10"), "shared"),
        (IPNetwork.Parse("127.0.0.0/8"), "loopback"), (IPNetwork.Parse("::1/128"), "loopback"),
        (IPNetwork.Parse("169.254.0.0/16"), "link-local"), (IPNetwork.Parse("fe80::/10"), "link-local"),
        (IPNetwork.Parse("192.0.2.0/24"), "documentation"), (IPNetwork.Parse("198.51.100.0/24"), "documentation"), (IPNetwork.Parse("203.0.113.0/24"), "documentation"),
        (IPNetwork.Parse("2001:db8::/32"), "documentation"), (IPNetwork.Parse("3fff::/20"), "documentation"),
        (IPNetwork.Parse("198.18.0.0/15"), "testing"),
        (IPNetwork.Parse("224.0.0.0/4"), "multicast"), (IPNetwork.Parse("ff00::/8"), "multicast"),
        (IPNetwork.Parse("0.0.0.0/8"), "reserved"), (IPNetwork.Parse("192.0.0.0/24"), "reserved"), (IPNetwork.Parse("240.0.0.0/4"), "reserved"),
    ];
    private static readonly IPNetwork GlobalV6 = IPNetwork.Parse("2000::/3");

    private static readonly Dictionary<string, string> RegistryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["rdap.arin.net"] = "ARIN", ["rdap.db.ripe.net"] = "RIPE NCC", ["rdap.apnic.net"] = "APNIC", ["rdap.lacnic.net"] = "LACNIC", ["rdap.afrinic.net"] = "AFRINIC",
        ["rdap.registro.br"] = "NIC.br", // LACNIC sends Brazil's addresses there.
    };

    // Null for anything that isn't a registry. APNIC sends some countries' addresses to servers such as krnic.rdap.apnic.net.
    private static string? RegistryName(Uri? uri) => uri is null || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ? null
        : RegistryNames.GetValueOrDefault(uri.Host) ?? (NationalRegistry().Match(uri.Host) is { Success: true } match ? match.Groups[1].Value.ToUpperInvariant() : null);

    /// <summary>Asks the Killer Tools Worker, which keeps nothing, for this computer's public address.</summary>
    public static async Task<OwnIpAddress> OwnAsync(HttpClient? client = null, CancellationToken cancellationToken = default)
    {
        using var response = await (client ?? Client).GetAsync(OwnAddress, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var document = await ReadBoundedJsonAsync(response, 8_192, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (!IPAddress.TryParse(GetString(root, "address"), out var address)) throw new InvalidDataException("Invalid address response.");
        return new(address.ToString(), root.TryGetProperty("asn", out var asn) && asn.ValueKind == JsonValueKind.Number && asn.TryGetInt32(out var number) ? number : null,
            GetString(root, "provider"), GetString(root, "city"), GetString(root, "region"), GetString(root, "country"));
    }

    /// <summary>Asks the registry that gave the address out. The address goes to no one else.</summary>
    public static async Task<IpAddressOwner> LookupAsync(string address, HttpClient? client = null, CancellationToken cancellationToken = default)
    {
        var ip = Parse(address);
        var text = ip.ToString();
        if (Special(ip) is { } special) return new(text, special, null, null, null, null, null, null, null, null);

        var activeClient = client ?? Client;
        var uri = new Uri(await RegistryAsync(ip, activeClient, cancellationToken).ConfigureAwait(false), $"ip/{text}");
        for (var redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.ParseAdd("application/rdap+json");
            using var response = await activeClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
            {
                uri = new Uri(uri, location);
                if (redirects == MaxRedirects || RegistryName(uri) is null) throw new HttpRequestException("The registry sent the lookup somewhere unexpected.");
                continue;
            }
            if (response.StatusCode == HttpStatusCode.NotFound) throw new KeyNotFoundException($"The registry has no record of {text}.");
            response.EnsureSuccessStatusCode();
            using var document = await ReadBoundedJsonAsync(response, 262_144, cancellationToken).ConfigureAwait(false);
            return Describe(text, RegistryName(uri), document.RootElement);
        }
    }

    // Windows also reads "1", "127.1" and "010.0.0.1" as addresses, and not the way most people mean them.
    private static IPAddress Parse(string address)
    {
        address = address.Trim();
        if (address.Length > 45 || address.Contains(':') ? address.AsSpan().ContainsAnyExcept("0123456789abcdefABCDEF:.") : !Ipv4Text().IsMatch(address)) throw new FormatException("Invalid IP address.");
        if (!IPAddress.TryParse(address, out var ip)) throw new FormatException("Invalid IP address.");
        return ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
    }

    private static string? Special(IPAddress ip)
    {
        foreach (var (block, kind) in SpecialBlocks) if (block.Contains(ip)) return kind;
        return ip.AddressFamily == AddressFamily.InterNetworkV6 && !GlobalV6.Contains(ip) ? "reserved" : null;
    }

    private static async Task<Uri> RegistryAsync(IPAddress ip, HttpClient client, CancellationToken cancellationToken)
    {
        var list = ip.AddressFamily == AddressFamily.InterNetwork ? "ipv4" : "ipv6";
        using var response = await client.GetAsync($"https://data.iana.org/rdap/{list}.json", HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var document = await ReadBoundedJsonAsync(response, 65_536, cancellationToken).ConfigureAwait(false);
        Uri? best = null;
        var length = -1;
        foreach (var service in Items(document.RootElement, "services"))
        {
            if (service.ValueKind != JsonValueKind.Array || service.GetArrayLength() < 2) continue;
            var endpoint = Texts(service[1]).Select(value => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null).FirstOrDefault(uri => RegistryName(uri) is not null);
            if (endpoint is null) continue;
            foreach (var text in Texts(service[0]))
                if (IPNetwork.TryParse(text, out var block) && block.PrefixLength > length && block.Contains(ip)) (best, length) = (endpoint, block.PrefixLength);
        }
        return best ?? throw new InvalidOperationException("No registry is listed for this address.");
    }

    private static IpAddressOwner Describe(string address, string? registry, JsonElement root)
    {
        // The account that maintains a record can be a registrant too, but it isn't an organization.
        var owner = Items(root, "entities").FirstOrDefault(entity => HasRole(entity, "registrant") && Card(entity, "kind") == "org");
        var name = owner.ValueKind == JsonValueKind.Object ? Card(owner, "fn") : null;
        // Older records have the owner in the first line of the description. Remarks with a type are the registry's own notices.
        name ??= Items(root, "remarks").Where(remark => GetString(remark, "type") is null).SelectMany(remark => Items(remark, "description")).Where(line => line.ValueKind == JsonValueKind.String).Select(line => line.GetString()!.Trim()).FirstOrDefault(line => line.Length > 0);
        var country = GetString(root, "country") ?? (owner.ValueKind == JsonValueKind.Object ? PostalCountry(owner) : null);
        return new(address, null, Short(name), Short(GetString(root, "name")), Range(root), Short(country), registry,Date(root, "registration"), Date(root, "last changed"), Short(AbuseEmail(root, 0)));
    }

    private static string? Range(JsonElement root)
    {
        var blocks = Items(root, "cidr0_cidrs").Select(block => (Prefix: GetString(block, "v4prefix") ?? GetString(block, "v6prefix"), Length: block.TryGetProperty("length", out var length) ? length.ToString() : null)).ToArray();
        if (blocks.Length is > 0 and <= 10 && blocks.All(block => block.Prefix is not null && block.Length is not null)) return string.Join(", ", blocks.Select(block => $"{block.Prefix}/{block.Length}"));
        return GetString(root, "startAddress") is { } start && GetString(root, "endAddress") is { } end ? $"{start} - {end}" : null;
    }

    private static string? AbuseEmail(JsonElement parent, int depth)
    {
        if (depth == 3) return null;
        var entities = Items(parent, "entities").ToArray();
        return entities.Where(entity => HasRole(entity, "abuse")).Select(entity => Card(entity, "email")).FirstOrDefault(email => email is not null)
            ?? entities.Select(entity => AbuseEmail(entity, depth + 1)).FirstOrDefault(email => email is not null);
    }

    private static string? Date(JsonElement root, string action) => Items(root, "events").Where(item => GetString(item, "eventAction") == action).Select(item => GetString(item, "eventDate")).FirstOrDefault(date => date is { Length: >= 10 })?[..10];
    private static bool HasRole(JsonElement entity, string role) => Items(entity, "roles").Any(item => item.ValueKind == JsonValueKind.String && item.GetString() == role);

    // A contact card is ["vcard", [[name, parameters, type, value], ...]].
    private static IEnumerable<JsonElement> CardRows(JsonElement entity, string name) => entity.TryGetProperty("vcardArray", out var card) && card.ValueKind == JsonValueKind.Array && card.GetArrayLength() == 2 && card[1].ValueKind == JsonValueKind.Array
        ? card[1].EnumerateArray().Where(row => row.ValueKind == JsonValueKind.Array && row.GetArrayLength() >= 4 && row[0].ValueKind == JsonValueKind.String && row[0].GetString() == name)
        : [];
    private static string? Card(JsonElement entity, string name) => CardRows(entity, name).Select(row => row[3]).Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!.Trim()).FirstOrDefault(value => value.Length > 0);
    private static string? PostalCountry(JsonElement entity) => CardRows(entity, "adr").Select(row => GetString(row[1], "label")?.Split('\n')[^1].Trim()).FirstOrDefault(line => !string.IsNullOrEmpty(line));

    private static async Task<JsonDocument> ReadBoundedJsonAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0) break;
            if (buffer.Length + read > maxBytes) throw new InvalidDataException("The response is too large.");
            buffer.Write(chunk, 0, read);
        }
        buffer.Position = 0;
        return await JsonDocument.ParseAsync(buffer, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<JsonElement> Items(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var items) && items.ValueKind == JsonValueKind.Array ? items.EnumerateArray() : [];
    private static IEnumerable<string> Texts(JsonElement value) => value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!) : [];
    private static string? GetString(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    private static string? Short(string? value) => value is { Length: > 200 } ? value[..200] : value;

    [GeneratedRegex(@"^(?:(?:0|[1-9]\d{0,2})\.){3}(?:0|[1-9]\d{0,2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Ipv4Text();
    [GeneratedRegex(@"^([a-z]{2,10})\.rdap\.apnic\.net\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NationalRegistry();
}
