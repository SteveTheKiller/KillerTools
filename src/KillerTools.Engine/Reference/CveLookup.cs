using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace KillerTools.Engine.Reference;

public sealed record CveChain([property: JsonPropertyName("name")] string Name, [property: JsonPropertyName("otherCves")] IReadOnlyList<string> OtherCves);
/// <summary>One vulnerability. Its id is the CVE number, or GitHub's number when it has no CVE number.</summary>
public sealed record CveSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("published")] string? Published,
    [property: JsonPropertyName("lastModified")] string? LastModified,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("severity")] string? Severity,
    [property: JsonPropertyName("score")] double? Score,
    [property: JsonPropertyName("vector")] string? Vector,
    [property: JsonPropertyName("cisaExploited")] bool CisaExploited,
    [property: JsonPropertyName("chains")] IReadOnlyList<CveChain> Chains,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("foundIn")] IReadOnlyList<string> FoundIn,
    [property: JsonPropertyName("ghsaId")] string? GhsaId,
    [property: JsonPropertyName("summary")] string? Summary,
    [property: JsonPropertyName("project")] string? Project);
/// <summary>What a source did for this search. Its status is answered, notAsked, limitReached or unavailable.</summary>
public sealed record CveSource(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("message")] string? Message);
public sealed record CveLookupResult(
    [property: JsonPropertyName("totalResults")] int TotalResults,
    [property: JsonPropertyName("results")] IReadOnlyList<CveSummary> Results,
    [property: JsonPropertyName("aliasIds")] IReadOnlyList<string>? AliasIds,
    [property: JsonPropertyName("sources")] IReadOnlyList<CveSource> Sources);

public static partial class CveLookup
{
    private const int PageSize = 10;
    private const string DatabaseName = "NVD";
    private const string Proxy ="https://nvd-proxy.cst-498.workers.dev/";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly IReadOnlyDictionary<string, string[]> Aliases = LoadAliases();
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<CveChain>> Chains = LoadChains();
    private static readonly Dictionary<string, (DateTimeOffset Until, JsonElement Value)> Cache = new(StringComparer.Ordinal);
    private static readonly object CacheLock = new();

    public static async Task<CveLookupResult> LookupAsync(string query, HttpClient? client = null, CancellationToken cancellationToken = default)
    {
        query = query.Trim();
        if (query.Length is < 2 or > 80) throw new ArgumentOutOfRangeException(nameof(query));
        client ??= Client;
        Aliases.TryGetValue(query.ToLowerInvariant(), out var aliasIds);
        if (aliasIds is not null)
        {
            var pages = await Task.WhenAll(aliasIds.Take(10).Select(id => FetchAsync(id, true, client, cancellationToken))).ConfigureAwait(false);
            CveSummary[] named = [.. pages.SelectMany(Vulnerabilities).Select(Parse)];
            return new CveLookupResult(named.Length, named, aliasIds, [Answered(), GitHubAdvisories.NotAsked("The name belongs to CVE numbers that the NVD was asked for.")]);
        }

        var github = new GitHubAdvisories(client, cancellationToken);
        if (GitHubAdvisories.IsAdvisoryNumber(query)) return await LookupAdvisoryAsync(query, github, client, cancellationToken).ConfigureAwait(false);

        var exact = CveIdRegex().IsMatch(query);
        var search = exact ? null : github.SearchAsync(query);
        (int Total, IReadOnlyList<CveSummary> Results) database = (0, []);
        Exception? problem = null;
        try { database = await SearchDatabaseAsync(query, exact, client, cancellationToken).ConfigureAwait(false); }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested) { problem = exception; }

        var (advisories, source) = search is not null ? await search.ConfigureAwait(false)
            : database.Results.Count == 0 ? await github.FindCveAsync(query).ConfigureAwait(false)
            : ([], GitHubAdvisories.NotAsked("The NVD has this CVE."));
        // Without the database, an empty answer would look as if there was nothing to find.
        if (problem is not null && advisories.Count == 0) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(problem);

        var results = Merge(database.Results, advisories);
        return new CveLookupResult(System.Math.Max(database.Total + advisories.Count(item => item.Id == item.GhsaId), results.Count), results, null, [problem is null ? Answered() : Unavailable(), source]);
    }

    private static async Task<CveLookupResult> LookupAdvisoryAsync(string query, GitHubAdvisories github, HttpClient client, CancellationToken cancellationToken)
    {
        var (advisories, source) = await github.SearchAsync(query).ConfigureAwait(false);
        if (advisories.Count == 0 || advisories[0].Id == advisories[0].GhsaId)
            return new CveLookupResult(advisories.Count, advisories, null, [new CveSource(DatabaseName, "notAsked", "The NVD is searched by CVE number, and none is known for this advisory."), source]);
        IReadOnlyList<CveSummary> record = [];
        var database = Answered();
        try { record = (await SearchDatabaseAsync(advisories[0].Id, true, client, cancellationToken).ConfigureAwait(false)).Results; }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { database = Unavailable(); }
        var results = Merge(record, advisories);
        return new CveLookupResult(results.Count, results, null, [database, source]);
    }

    private static async Task<(int Total, IReadOnlyList<CveSummary> Results)> SearchDatabaseAsync(string query, bool exact, HttpClient client, CancellationToken cancellationToken)
    {
        var page = await FetchAsync(query, exact, client, cancellationToken).ConfigureAwait(false);
        var vulnerabilities = Vulnerabilities(page).ToArray();
        var totalResults = page.TryGetProperty("totalResults", out var total) && total.TryGetInt32(out var count) ? count : vulnerabilities.Length;
        // The database lists the oldest first and can't turn that around, so the newest are on its last page.
        if (!exact && totalResults > PageSize)
            vulnerabilities = Vulnerabilities(await FetchAsync(query, false, client, cancellationToken, totalResults - PageSize).ConfigureAwait(false)).ToArray();
        return (totalResults, [.. vulnerabilities.OrderByDescending(item => item.TryGetProperty("cve", out var cve) ? String(cve, "published") : null, StringComparer.Ordinal).Take(PageSize).Select(Parse)]);
    }

    /// <summary>A CVE that both have keeps the database's record, with GitHub's number and title. GitHub adds up to ten more.</summary>
    private static IReadOnlyList<CveSummary> Merge(IReadOnlyList<CveSummary> database, IReadOnlyList<CveSummary> advisories)
    {
        if (advisories.Count == 0) return database;
        var known = database.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var both = database.Select(item => advisories.FirstOrDefault(advisory => string.Equals(advisory.Id, item.Id, StringComparison.OrdinalIgnoreCase)) is { } advisory
            ? item with { FoundIn = [DatabaseName, GitHubAdvisories.Name], GhsaId = advisory.GhsaId, Summary = advisory.Summary, Project = advisory.Project } : item);
        return [.. both.Concat(advisories.Where(advisory => !known.Contains(advisory.Id)).Take(PageSize)).OrderByDescending(item => item.Published, StringComparer.Ordinal)];
    }

    private static CveSource Answered() => new(DatabaseName, "answered", null);
    private static CveSource Unavailable() => new(DatabaseName, "unavailable", "The NVD couldn't be asked, so its CVEs are missing here.");

    private static async Task<JsonElement> FetchAsync(string query, bool exact, HttpClient client, CancellationToken cancellationToken, int start = 0)
    {
        var key = $"{(exact ? "id" : "keyword")}:{start}:{query}";
        if (Cached(key) is { } cached) return cached;
        var url = exact
            ? $"{Proxy}?cveId={Uri.EscapeDataString(query.ToUpperInvariant())}"
            : $"{Proxy}?keywordSearch={Uri.EscapeDataString(query)}&keywordExactMatch=&resultsPerPage={PageSize}{(start == 0 ? "" : $"&startIndex={start}")}";
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await ReadBoundedAsync(stream, cancellationToken).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty("vulnerabilities", out var values) || values.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Invalid CVE response");
        var root = document.RootElement.Clone();
        Keep(key, root);
        return root;
    }

    internal static JsonElement? Cached(string key)
    {
        lock (CacheLock) return Cache.TryGetValue(key, out var cached) && cached.Until > DateTimeOffset.UtcNow ? cached.Value : null;
    }

    internal static void Keep(string key, JsonElement value)
    {
        lock (CacheLock)
        {
            if (Cache.Count >= 64) Cache.Remove(Cache.Keys.First());
            Cache[key] = (DateTimeOffset.UtcNow.AddMinutes(5), value);
        }
    }

    private static IEnumerable<JsonElement> Vulnerabilities(JsonElement page) => page.GetProperty("vulnerabilities").EnumerateArray().Select(item => item.Clone());

    private static CveSummary Parse(JsonElement item)
    {
        if (!item.TryGetProperty("cve", out var cve) || !cve.TryGetProperty("id", out var idValue) || idValue.ValueKind != JsonValueKind.String) throw new InvalidDataException("Invalid CVE");
        var id = idValue.GetString()!;
        var description = cve.TryGetProperty("descriptions", out var descriptions) && descriptions.ValueKind == JsonValueKind.Array
            ? descriptions.EnumerateArray().FirstOrDefault(value => String(value, "lang") == "en")
            : default;
        var descriptionText = description.ValueKind == JsonValueKind.Object ? String(description, "value") ?? "" : "";
        if (descriptionText.Length > 1500) descriptionText = descriptionText[..1500];
        JsonElement score = default;
        string? severity = null;
        if (cve.TryGetProperty("metrics", out var metrics) && metrics.ValueKind == JsonValueKind.Object)
        {
            foreach (var name in new[] { "cvssMetricV40", "cvssMetricV31", "cvssMetricV30", "cvssMetricV2" })
            {
                if (!metrics.TryGetProperty(name, out var metric) || metric.ValueKind != JsonValueKind.Array || metric.GetArrayLength() == 0) continue;
                var first = metric[0];
                if (!first.TryGetProperty("cvssData", out score) || score.ValueKind != JsonValueKind.Object) continue;
                // CVSS 2 has its severity beside the data, the newer ones inside.
                severity = String(score, "baseSeverity") ?? String(first, "baseSeverity");
                break;
            }
        }
        var vector = score.ValueKind == JsonValueKind.Object ? String(score, "vectorString") : null;
        var baseScore = score.ValueKind == JsonValueKind.Object && score.TryGetProperty("baseScore", out var number) && number.TryGetDouble(out var value) ? value : (double?)null;
        return new CveSummary(id, String(cve, "published"), String(cve, "lastModified"), descriptionText, severity, baseScore, vector, cve.TryGetProperty("cisaExploitAdd", out _), ChainsOf(id), $"https://nvd.nist.gov/vuln/detail/{id}", [DatabaseName], null, null, null);
    }

    internal static IReadOnlyList<CveChain> ChainsOf(string? cve) => cve is null ? [] : Chains.GetValueOrDefault(cve.ToUpperInvariant()) ?? [];
    internal static string? String(JsonElement value, string name) => value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    internal static async Task<JsonDocument> ReadBoundedAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0) break;
            if (buffer.Length + read > 2_097_152) throw new InvalidDataException("CVE response too large");
            buffer.Write(chunk, 0, read);
        }
        buffer.Position = 0;
        return await JsonDocument.ParseAsync(buffer, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static IReadOnlyDictionary<string, string[]> LoadAliases()
    {
        using var stream = Resource("cve-aliases.json");
        return JsonSerializer.Deserialize<Dictionary<string, string[]>>(stream) ?? throw new InvalidDataException("CVE aliases are invalid.");
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<CveChain>> LoadChains()
    {
        using var stream = Resource("cve-chains.json");
        using var document = JsonDocument.Parse(stream);
        var result = new Dictionary<string, List<CveChain>>(StringComparer.OrdinalIgnoreCase);
        foreach (var chain in document.RootElement.EnumerateArray())
        {
            var name = chain.GetProperty("name").GetString()!;
            var ids = chain.GetProperty("cves").EnumerateArray().Select(value => value.GetString()!.ToUpperInvariant()).ToArray();
            foreach (var id in ids) (result.TryGetValue(id, out var list) ? list : result[id] = []).Add(new CveChain(name, ids.Where(other => other != id).ToArray()));
        }
        return result.ToDictionary(item => item.Key, item => (IReadOnlyList<CveChain>)item.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static Stream Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream($"KillerTools.Engine.Data.{name}") ?? throw new InvalidOperationException($"{name} is missing.");
    [GeneratedRegex("^CVE-\\d{4}-\\d{4,}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex CveIdRegex();
}
