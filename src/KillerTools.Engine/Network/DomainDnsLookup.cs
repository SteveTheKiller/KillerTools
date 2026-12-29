using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerTools.Engine.Network;

public sealed record DnsAnswer(string? Name, int? Type, int? Ttl, string? Data)
{
    // An unknown type is written the way RFC 3597 has it.
    public string? TypeName => Type switch
    {
        null => null, 1 => "A", 2 => "NS", 5 => "CNAME", 6 => "SOA", 12 => "PTR", 15 => "MX", 16 => "TXT", 28 => "AAAA", 33 => "SRV",
        39 => "DNAME", 43 => "DS", 46 => "RRSIG", 47 => "NSEC", 48 => "DNSKEY", 50 => "NSEC3", 52 => "TLSA", 64 => "SVCB", 65 => "HTTPS", 257 => "CAA",
        _ => $"TYPE{Type}",
    };
}
public sealed record DnsLookupResult(int? Status, IReadOnlyList<DnsAnswer> Answers);

/// <summary>One public resolver's answer. Ttl is the shortest remaining cache time of its records, in seconds.</summary>
public sealed record DnsResolverAnswer(string Name, bool Filters, bool Answered, int? Status, int? Ttl, IReadOnlyList<DnsAnswer> Answers);

/// <summary>Agree is null when fewer than two resolvers answered.</summary>
public sealed record DnsPropagationResult(string Name, string Type, bool? Agree, IReadOnlyList<DnsResolverAnswer> Resolvers);

public static partial class DomainDnsLookup
{
    private static readonly HashSet<string> RecordTypes = ["A", "AAAA", "MX", "TXT", "CNAME", "NS", "CAA", "SRV"];
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(8) };

    private const string Cloudflare = "https://cloudflare-dns.com/dns-query";

    // Public resolvers whose own documentation describes this JSON lookup. AdGuard's blocks ads and malware.
    private static readonly (string Name, string Address, bool Filters)[] Resolvers =
        [("Cloudflare", Cloudflare, false), ("Google", "https://dns.google/resolve", false), ("AdGuard", "https://dns.adguard-dns.com/resolve", true)];

    public static Task<DnsLookupResult> LookupAsync(string name, string type = "A", HttpClient? client = null, CancellationToken cancellationToken = default)
    {
        (name, type) = Checked(name, type);
        return AskAsync(Cloudflare, name, type, client, cancellationToken);
    }

    /// <summary>Asks each public resolver for the same record and says whether they agree. One that can't be reached doesn't cost the others' answers.</summary>
    public static async Task<DnsPropagationResult> CompareResolversAsync(string name, string type = "A", HttpClient? client = null, CancellationToken cancellationToken = default)
    {
        (name, type) = Checked(name, type);
        var answers = await Task.WhenAll(Resolvers.Select(async resolver =>
        {
            try
            {
                var result = await AskAsync(resolver.Address, name, type, client, cancellationToken).ConfigureAwait(false);
                return new DnsResolverAnswer(resolver.Name, resolver.Filters, result.Status is not null, result.Status, result.Answers.Min(answer => answer.Ttl), result.Answers);
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or InvalidOperationException || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return new DnsResolverAnswer(resolver.Name, resolver.Filters, false, null, null, []);
            }
        })).ConfigureAwait(false);
        var records = answers.Where(answer => answer.Answered).Select(answer => Comparable(answer, type)).ToArray();
        return new(name, type, records.Length < 2 ? null : records.Distinct().Count() == 1, answers);
    }

    // The order and the remaining cache time differ between resolvers that hold the same records, and so does the way they write a name, an address or a text.
    private static string Comparable(DnsResolverAnswer answer, string type) => $"{answer.Status}\n" + string.Join('\n', answer.Answers.Where(record => record.TypeName == type).Select(record =>
    {
        var data = (record.Data ?? "").Trim();
        if (type is "TXT") return data.StartsWith('"') && data.EndsWith('"') ? TextBreak().Replace(data, "").Trim('"') : data;
        if (type is "AAAA" && System.Net.IPAddress.TryParse(data, out var address)) return address.ToString();
        return data.TrimEnd('.').ToLowerInvariant();
    }).Distinct().Order(StringComparer.Ordinal));

    private static (string Name, string Type) Checked(string name, string type)
    {
        name = name.Trim().ToLowerInvariant();
        if (!DnsName().IsMatch(name)) throw new FormatException("Invalid DNS name.");
        return RecordTypes.Contains(type) ? (name, type) : throw new ArgumentException("Unknown DNS record type.", nameof(type));
    }

    private static async Task<DnsLookupResult> AskAsync(string resolver, string name, string type, HttpClient? client, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{resolver}?name={Uri.EscapeDataString(name)}&type={type}");
        request.Headers.Accept.ParseAdd("application/dns-json");
        using var response = await (client ?? Client).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await ReadBoundedJsonAsync(stream, 32_768, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        int? status = root.TryGetProperty("Status", out var statusElement) && statusElement.TryGetInt32(out var statusValue) ? statusValue : null;
        var answers = new List<DnsAnswer>();
        if (root.TryGetProperty("Answer", out var answerElements) && answerElements.ValueKind == JsonValueKind.Array)
        {
            foreach (var answer in answerElements.EnumerateArray().Take(30))
            {
                answers.Add(new(GetString(answer, "name"), GetInteger(answer, "type"), GetInteger(answer, "TTL"), Truncate(GetString(answer, "data"), 4096)));
            }
        }
        return new(status, answers);
    }

    private static async Task<JsonDocument> ReadBoundedJsonAsync(Stream stream, int maxBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0) break;
            if (buffer.Length + read > maxBytes) throw new InvalidDataException("DNS response is too large.");
            buffer.Write(chunk, 0, read);
        }
        buffer.Position = 0;
        return await JsonDocument.ParseAsync(buffer, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static string? GetString(JsonElement value, string name) => value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    private static int? GetInteger(JsonElement value, string name) => value.TryGetProperty(name, out var property) && property.TryGetInt32(out var number) ? number : null;
    private static string? Truncate(string? value, int length) => value is not null && value.Length > length ? value[..length] : value;

    [GeneratedRegex("^(?:[a-z0-9_](?:[a-z0-9_-]{0,61}[a-z0-9_])?\\.)+(?:[a-z]{2,63}|xn--[a-z0-9-]{1,58}[a-z0-9])$", RegexOptions.CultureInvariant)]
    private static partial Regex DnsName();

    [GeneratedRegex("(?<!\\\\)\"\\s+\"", RegexOptions.CultureInvariant)]
    private static partial Regex TextBreak();
}
