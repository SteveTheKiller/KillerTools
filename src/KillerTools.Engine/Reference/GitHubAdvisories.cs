using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerTools.Engine.Reference;

/// <summary>One search in GitHub's public security advisories, without an account. It never fails the CVE search, it says what is missing.</summary>
internal sealed partial class GitHubAdvisories(HttpClient client, CancellationToken cancellationToken)
{
    public const string Name = "GitHub";
    private const string Api = "https://api.github.com";
    private const int DescriptionLength = 600;
    // The database is asked at the same time, and a slow GitHub mustn't use up the time for both.
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(6);
    private readonly object problemLock = new();
    private bool failed;
    private bool limited;
    private DateTimeOffset? limitEnds;

    public static bool IsAdvisoryNumber(string query) => AdvisoryNumberRegex().IsMatch(query);

    public static CveSource NotAsked(string reason) => new(Name, "notAsked", reason);

    /// <summary>Finds advisories by advisory number, owner/repository, or one package or project name.</summary>
    public async Task<(IReadOnlyList<CveSummary> Results, CveSource Source)> SearchAsync(string query)
    {
        if (query.Any(char.IsWhiteSpace)) return ([], NotAsked("GitHub is searched by one package or project name, or by owner/repository. This search has several words."));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeLimit);
        if (IsAdvisoryNumber(query))
        {
            var number = $"GHSA-{query[5..].ToLowerInvariant()}";
            var advisory = await AskAsync($"/advisories/{number}", JsonValueKind.Object, deadline.Token).ConfigureAwait(false);
            var found = advisory is { } value ? Read([(value, null)]) : [];
            return Answer(found, found.Count == 0 ? $"GitHub's public list doesn't have {number}. An advisory that exists only in its project is found by the project's name or by owner/repository." : null);
        }
        var package = AskAsync($"/advisories?affects={Uri.EscapeDataString(query)}&per_page=20", JsonValueKind.Array, deadline.Token);
        var repository = RepositoryRegex().IsMatch(query) ? query : ProjectNameRegex().IsMatch(query) ? await FindRepositoryAsync(query, deadline.Token).ConfigureAwait(false) : null;
        var project = repository is null ? null : await AskAsync($"/repos/{repository}/security-advisories", JsonValueKind.Array, deadline.Token).ConfigureAwait(false);
        // The public list comes first, because its entry has more in it than the project's own.
        return Answer(Read([.. Items(await package.ConfigureAwait(false)).Select(item => (item, (string?)null)), .. Items(project).Select(item => (item, repository))]), null);
    }

    /// <summary>Finds the advisory for a CVE number.</summary>
    public async Task<(IReadOnlyList<CveSummary> Results, CveSource Source)> FindCveAsync(string cve)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeLimit);
        var answer = await AskAsync($"/advisories?cve_id={Uri.EscapeDataString(cve.ToUpperInvariant())}", JsonValueKind.Array, deadline.Token).ConfigureAwait(false);
        return Answer(Read([.. Items(answer).Select(item => (item, (string?)null))]), null);
    }

    private async Task<string?> FindRepositoryAsync(string name, CancellationToken deadline)
    {
        var answer = await AskAsync($"/search/repositories?q={Uri.EscapeDataString(name)}+in:name", JsonValueKind.Object, deadline).ConfigureAwait(false);
        if (answer is not { } found || !found.TryGetProperty("items", out var items)) return null;
        // Many projects can have the same name. The one with the most stars is the one people mean.
        var repository = Items(items)
            .Where(item => string.Equals(CveLookup.String(item, "name"), name, StringComparison.OrdinalIgnoreCase) && !(item.TryGetProperty("fork", out var fork) && fork.ValueKind == JsonValueKind.True))
            .OrderByDescending(item => item.TryGetProperty("stargazers_count", out var stars) && stars.ValueKind == JsonValueKind.Number && stars.TryGetInt64(out var count) ? count : 0)
            .Select(item => CveLookup.String(item, "full_name"))
            .FirstOrDefault();
        return repository is not null && RepositoryRegex().IsMatch(repository) ? repository : null;
    }

    private async Task<JsonElement?> AskAsync(string path, JsonValueKind kind, CancellationToken deadline)
    {
        try
        {
            if (CveLookup.Cached(path) is { } cached) return cached.ValueKind == JsonValueKind.Null ? null : cached;
            using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
            // GitHub refuses requests that don't name a program.
            request.Headers.UserAgent.ParseAdd("CveLookup/1.0");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                using var nothing = JsonDocument.Parse("null");
                CveLookup.Keep(path, nothing.RootElement.Clone());
                return null;
            }
            if (IsLimit(response))
            {
                lock (problemLock)
                {
                    limited = true;
                    var ends = LimitEnds(response);
                    if (ends > limitEnds || limitEnds is null) limitEnds = ends;
                }
                return null;
            }
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(deadline).ConfigureAwait(false);
            using var document = await CveLookup.ReadBoundedAsync(stream, deadline).ConfigureAwait(false);
            if (document.RootElement.ValueKind != kind) throw new InvalidDataException("Invalid advisory response");
            var root = document.RootElement.Clone();
            CveLookup.Keep(path, root);
            return root;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            lock (problemLock) failed = true;
            return null;
        }
    }

    private static bool IsLimit(HttpResponseMessage response) => response.StatusCode == HttpStatusCode.TooManyRequests
        || (response.StatusCode == HttpStatusCode.Forbidden && (response.Headers.RetryAfter is not null || Header(response, "x-ratelimit-remaining") == "0"));

    private static DateTimeOffset? LimitEnds(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter?.Delta is { } wait) return DateTimeOffset.UtcNow + wait;
        return long.TryParse(Header(response, "x-ratelimit-reset"), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds < 253_402_300_800 ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
    }

    private static string? Header(HttpResponseMessage response, string name) => response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;

    private (IReadOnlyList<CveSummary> Results, CveSource Source) Answer(IReadOnlyList<CveSummary> results, string? nothingFound)
    {
        var rest = results.Count == 0 ? "" : " Some advisories can be missing.";
        if (limited)
        {
            var ends = limitEnds is { } time ? $" It ends at {time.UtcDateTime.ToString("HH:mm", CultureInfo.InvariantCulture)} UTC." : "";
            return (results, new CveSource(Name, "limitReached", $"GitHub's limit for searches without an account is reached.{ends}{rest}"));
        }
        if (failed) return (results, new CveSource(Name, "unavailable", results.Count == 0 ? "GitHub couldn't be asked." : $"GitHub answered only in part.{rest}"));
        return (results, new CveSource(Name, "answered", nothingFound));
    }

    private static IEnumerable<JsonElement> Items(JsonElement? answer) => answer is { ValueKind: JsonValueKind.Array } items ? items.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object) : [];

    private static IReadOnlyList<CveSummary> Read(IReadOnlyList<(JsonElement Advisory, string? Repository)> advisories)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<CveSummary>();
        foreach (var (advisory, repository) in advisories)
        {
            if (CveLookup.String(advisory, "ghsa_id") is not { } number || !IsAdvisoryNumber(number)) continue;
            if (CveLookup.String(advisory, "withdrawn_at") is not null || CveLookup.String(advisory, "state") is not (null or "published")) continue;
            var cve = CveLookup.String(advisory, "cve_id");
            if (seen.Contains(number) || (cve is not null && seen.Contains(cve))) continue;
            seen.Add(number);
            if (cve is not null) seen.Add(cve);
            var (score, vector) = Score(advisory);
            var severity = CveLookup.String(advisory, "severity")?.ToUpperInvariant();
            var description = CveLookup.String(advisory, "description") ?? "";
            results.Add(new CveSummary(
                cve ?? number,
                CveLookup.String(advisory, "published_at"),
                CveLookup.String(advisory, "updated_at"),
                description.Length > DescriptionLength ? description[..DescriptionLength] : description,
                severity == "UNKNOWN" ? null : severity,
                score,
                vector,
                false,
                CveLookup.ChainsOf(cve),
                CveLookup.String(advisory, "html_url") is { } link && link.StartsWith("https://github.com/", StringComparison.Ordinal) ? link : $"https://github.com/advisories/{number}",
                [Name],
                number,
                CveLookup.String(advisory, "summary"),
                repository ?? Project(advisory)));
        }
        return [.. results.OrderByDescending(item => item.Published, StringComparer.Ordinal).ThenBy(item => item.GhsaId, StringComparer.Ordinal)];
    }

    private static (double? Score, string? Vector) Score(JsonElement advisory)
    {
        if (!advisory.TryGetProperty("cvss_severities", out var versions) || versions.ValueKind != JsonValueKind.Object) return (null, null);
        foreach (var name in new[] { "cvss_v4", "cvss_v3" })
        {
            // Without a vector the score is 0, which means that there is none.
            if (!versions.TryGetProperty(name, out var version) || version.ValueKind != JsonValueKind.Object || CveLookup.String(version, "vector_string") is not { } vector) continue;
            return (version.TryGetProperty("score", out var score) && score.ValueKind == JsonValueKind.Number ? score.GetDouble() : null, vector);
        }
        return (null, null);
    }

    private static string? Project(JsonElement advisory)
    {
        const string start = "https://github.com/";
        if (CveLookup.String(advisory, "source_code_location") is { } location && location.StartsWith(start, StringComparison.OrdinalIgnoreCase))
            return string.Join('/', location[start.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries).Take(2));
        if (!advisory.TryGetProperty("vulnerabilities", out var affected)) return null;
        return Items(affected).Select(item => item.TryGetProperty("package", out var package) && package.ValueKind == JsonValueKind.Object ? CveLookup.String(package, "name") : null).FirstOrDefault(name => name is not null);
    }

    [GeneratedRegex("^GHSA(?:-[a-z0-9]{4}){3}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex AdvisoryNumberRegex();
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9-]{0,38}/(?!\\.{1,2}$)[A-Za-z0-9._-]{1,100}$", RegexOptions.CultureInvariant)] private static partial Regex RepositoryRegex();
    [GeneratedRegex("^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)] private static partial Regex ProjectNameRegex();
}
