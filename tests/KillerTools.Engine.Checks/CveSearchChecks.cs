using System.Net;
using System.Reflection;
using System.Text.Json;
using KillerTools.Engine.Reference;

/// <summary>The CVE search with both of its sources, answered from recordings instead of the internet.</summary>
internal static class CveSearchChecks
{
    private const string Nothing = "{\"totalResults\":0,\"vulnerabilities\":[]}";

    public static void SharedAnswersFromGitHub()
    {
        using var recorded = Recorded();
        foreach (var expected in recorded.RootElement.GetProperty("cases").EnumerateArray())
        {
            var query = expected.GetProperty("query").GetString()!;
            using var client = Client(request => Answer(recorded, request));
            var result = Search(query, client);
            Equal((query, expected.GetProperty("status").GetString()), (query, GitHub(result).Status));
            Equal(string.Join(' ', expected.GetProperty("advisories").EnumerateArray().Select(id => id.GetString())), string.Join(' ', result.Results.Select(item => item.GhsaId)));
        }
    }

    public static void AdvisoryWithoutCveNumber()
    {
        using var recorded = Recorded();
        using var client = Client(request => Answer(recorded, request));
        var result = Search("killerpdf", client);
        Equal(3, result.TotalResults);
        var first = result.Results[0];
        Equal("GHSA-2vqv-q87c-324h", first.Id);
        Equal("GitHub", first.FoundIn.Single());
        Equal("MEDIUM", first.Severity);
        Equal(6.0, first.Score);
        Equal("CVSS:3.1/AV:L/AC:H/PR:L/UI:R/S:U/C:H/I:H/A:N", first.Vector);
        Equal("2026-12-30T06:29:23Z", first.Published);
        Equal("SteveTheKiller/KillerPDF", first.Project);
        Equal("Predictable scan folder in /tmp lets another user read, change or redirect a scan on Linux", first.Summary);
        Equal("https://github.com/SteveTheKiller/KillerPDF/security/advisories/GHSA-2vqv-q87c-324h", first.Url);
    }

    public static void SameCveIsShownOnce()
    {
        using var recorded = Recorded();
        using var client = Client(request => Answer(recorded, request, "{\"totalResults\":2,\"vulnerabilities\":[{\"cve\":{\"id\":\"CVE-2020-28500\",\"published\":\"2021-02-15T11:15:12.397\"}},{\"cve\":{\"id\":\"CVE-2026-4800\",\"published\":\"2026-03-31T20:16:29.660\"}}]}"));
        // A name of its own, because the engine keeps what the database said about lodash above.
        var result = Search("LODASH", client);
        Equal("CVE-2026-2950 CVE-2026-4800 CVE-2025-13465 CVE-2020-28500", string.Join(' ', result.Results.Select(item => item.Id)));
        var both = result.Results.Single(item => item.Id == "CVE-2026-4800");
        Equal("NVD GitHub", string.Join(' ', both.FoundIn));
        Equal("GHSA-r5fr-rjxr-66jc", both.GhsaId);
        Equal("https://nvd.nist.gov/vuln/detail/CVE-2026-4800", both.Url);
        // The newer CVSS version counts, once it has a vector.
        Equal(6.9, result.Results.Single(item => item.Id == "CVE-2025-13465").Score);
    }

    public static void OwnerAndRepositoryNeedNoSearch()
    {
        using var recorded = Recorded();
        var asked = new List<string>();
        using var client = Client(request => { asked.Add(request.RequestUri!.PathAndQuery); return Answer(recorded, request); });
        Search("acme/widget-7", client);
        Equal(true, asked.Contains("/repos/acme/widget-7/security-advisories"));
        Equal(false, asked.Any(path => path.StartsWith("/search/", StringComparison.Ordinal)));
    }

    public static void AdvisoryNumberBringsItsCve()
    {
        using var recorded = Recorded();
        using var client = Client(request => Answer(recorded, request, "{\"totalResults\":1,\"vulnerabilities\":[{\"cve\":{\"id\":\"CVE-2026-84008\",\"published\":\"2026-10-13T19:20:50.000\"}}]}"));
        var result = Search("GHSA-846f-f764-76mx", client);
        Equal("CVE-2026-84008", result.Results.Single().Id);
        Equal("NVD GitHub", string.Join(' ', result.Results.Single().FoundIn));
        // One that exists only in its project isn't in GitHub's public list, so the answer says how to find it.
        Equal(true, GitHub(Search("GHSA-2vqv-q87c-324h", client)).Message?.Contains("owner/repository", StringComparison.Ordinal));
    }

    public static void NamedCveAsksGitHubOnlyWhenMissing()
    {
        var asked = 0;
        using var client = Client(request =>
        {
            if (request.RequestUri!.Host != "api.github.com")
                return Json(request.RequestUri.Query.Contains("2031-10001", StringComparison.Ordinal) ? "{\"totalResults\":1,\"vulnerabilities\":[{\"cve\":{\"id\":\"CVE-2031-10001\"}}]}" : Nothing);
            asked++;
            return Json("[{\"ghsa_id\":\"GHSA-aaaa-bbbb-cccc\",\"cve_id\":\"CVE-2031-10002\",\"html_url\":\"https://github.com/advisories/GHSA-aaaa-bbbb-cccc\",\"severity\":\"high\",\"published_at\":\"2031-01-01T00:00:00Z\"}]");
        });
        Equal("notAsked", GitHub(Search("CVE-2031-10001", client)).Status);
        Equal(0, asked);
        Equal("GHSA-aaaa-bbbb-cccc", Search("CVE-2031-10002", client).Results.Single().GhsaId);
    }

    public static void GitHubLimitIsNamed()
    {
        using var client = Client(request => request.RequestUri!.Host == "api.github.com" ? Limited() : Json("{\"totalResults\":1,\"vulnerabilities\":[{\"cve\":{\"id\":\"CVE-2031-10003\"}}]}"));
        var result = Search("limited-word", client);
        Equal("CVE-2031-10003", result.Results.Single().Id);
        Equal("limitReached", GitHub(result).Status);
        Equal(true, GitHub(result).Message?.Contains("14:32 UTC", StringComparison.Ordinal));

        // The search has a smaller limit of its own, and what the package list said stays.
        using var half = Client(request => request.RequestUri!.Host != "api.github.com" ? Json(Nothing) : request.RequestUri.AbsolutePath == "/advisories"
            ? Json("[{\"ghsa_id\":\"GHSA-dddd-eeee-ffff\",\"html_url\":\"https://github.com/advisories/GHSA-dddd-eeee-ffff\",\"severity\":\"low\",\"published_at\":\"2031-01-01T00:00:00Z\"}]") : Limited());
        var partly = Search("half-limited-word", half);
        Equal("GHSA-dddd-eeee-ffff", partly.Results.Single().Id);
        Equal("limitReached", GitHub(partly).Status);

        // GitHub also refuses with 403 for other reasons.
        using var refused = Client(request => request.RequestUri!.Host == "api.github.com" ? new HttpResponseMessage(HttpStatusCode.Forbidden) : Json(Nothing));
        Equal("unavailable", GitHub(Search("refused-word", refused)).Status);
    }

    public static void OneSourceDownLeavesTheOther()
    {
        // No answer at all, and one that isn't what was asked for.
        foreach (var (word, answer) in new (string, Func<HttpResponseMessage>)[] { ("down-word", () => throw new HttpRequestException("down")), ("odd-word", () => Json("{}")), ("broken-word", () => Json("<html>")) })
        {
            using var client = Client(request => request.RequestUri!.Host == "api.github.com" ? answer() : Json("{\"totalResults\":1,\"vulnerabilities\":[{\"cve\":{\"id\":\"CVE-2031-10004\"}}]}"));
            var result = Search(word, client);
            Equal((word, "CVE-2031-10004", "unavailable"), (word, result.Results.Single().Id, GitHub(result).Status));
        }
        using var slow = new HttpClient(new Handler(async (request, cancellationToken) =>
        {
            if (request.RequestUri!.Host == "api.github.com") await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return Json("{\"totalResults\":1,\"vulnerabilities\":[{\"cve\":{\"id\":\"CVE-2031-10005\"}}]}");
        }));
        var waited = Search("slow-word", slow);
        Equal(("CVE-2031-10005", "unavailable"), (waited.Results.Single().Id, GitHub(waited).Status));

        using var recorded = Recorded();
        using var withoutDatabase = Client(request => request.RequestUri!.Host == "api.github.com" ? Answer(recorded, request) : new HttpResponseMessage(HttpStatusCode.BadGateway));
        var onlyGitHub = Search("KillerPDF", withoutDatabase);
        Equal((3, "unavailable"), (onlyGitHub.Results.Count, onlyGitHub.Sources.Single(source => source.Name == "NVD").Status));
        // Without either, the search fails instead of saying that there is nothing.
        try { Search("nothing-here", withoutDatabase); }
        catch (HttpRequestException) { return; }
        throw new InvalidOperationException("A search without the database and without results didn't fail.");
    }

    public static void GitHubIsAskedAnonymously()
    {
        var agents = new List<string>();
        using var client = Client(request =>
        {
            if (request.RequestUri!.Host == "api.github.com") agents.Add(request.Headers.UserAgent.ToString());
            return Json(request.RequestUri.Host != "api.github.com" ? Nothing : request.RequestUri.AbsolutePath == "/advisories" ? "[]" : "{\"items\":[]}");
        });
        Search("agent-word", client);
        Search("agent-word", client);
        // Two questions, and the second search is answered from memory.
        Equal("CveLookup/1.0 CveLookup/1.0", string.Join(' ', agents));
    }

    private static CveLookupResult Search(string query, HttpClient client) => CveLookup.LookupAsync(query, client).GetAwaiter().GetResult();
    private static CveSource GitHub(CveLookupResult result) => result.Sources.Single(source => source.Name == "GitHub");
    private static HttpClient Client(Func<HttpRequestMessage, HttpResponseMessage> answer) => new(new Handler((request, _) => Task.FromResult(answer(request))));
    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static HttpResponseMessage Limited()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
        response.Headers.Add("x-ratelimit-remaining", "0");
        response.Headers.Add("x-ratelimit-reset", new DateTimeOffset(2031, 1, 1, 14, 32, 0, TimeSpan.Zero).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
        return response;
    }

    private static JsonDocument Recorded()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KillerTools.Engine.Checks.Data.github-advisories.json")!;
        return JsonDocument.Parse(stream);
    }

    private static HttpResponseMessage Answer(JsonDocument recorded, HttpRequestMessage request, string database = Nothing)
    {
        if (request.RequestUri!.Host != "api.github.com") return Json(database);
        // GitHub doesn't care about capitals here.
        foreach (var answer in recorded.RootElement.GetProperty("answers").EnumerateObject())
            if (string.Equals(answer.Name, request.RequestUri.PathAndQuery, StringComparison.OrdinalIgnoreCase)) return Json(answer.Value.GetRawText());
        return request.RequestUri.AbsolutePath switch
        {
            "/advisories" => Json("[]"),
            "/search/repositories" => Json("{\"items\":[]}"),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => answer(request, cancellationToken);
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new InvalidOperationException($"Expected {expected}, received {actual}.");
    }
}
