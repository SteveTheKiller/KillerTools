using KillerTools.Engine.Documents;
using KillerTools.Engine.Math;
using KillerTools.Engine.Network;
using KillerTools.Engine.Numbers;
using KillerTools.Engine.Photography;
using KillerTools.Engine.Reference;
using KillerTools.Engine.Security;
using KillerTools.Engine.Text;
using KillerTools.Engine.Web;
using Math = System.Math;

// Answers that looked right and weren't, one check for each.
internal static class UtilityAnswerChecks
{
    public static void SpfIsAlwaysValid()
    {
        // The name people use for a mail service becomes that service's own include.
        Equal("v=spf1 include:spf.protection.outlook.com include:_spf.google.com ip4:203.0.113.45 -all",
            EmailRecords.BuildSpf(["microsoft365", "Google Workspace", "include:_spf.google.com"], ["203.0.113.45"], "-all"));
        Equal("v=spf1 a mx:mail.example.com mx/24 exists:%{i}.spf.example.com include:example.com ip6:2001:db8::1 ~all",
            EmailRecords.BuildSpf(["a", "mx:mail.example.com", "mx/24", "exists:%{i}.spf.example.com", "include:example.com"], ["2001:db8::1"], "~all"));

        foreach (var provider in new[] { "contoso", "", " ", "example.com", "include:", "include:not a domain", "include:-bad.example", "include:example", "-all", "all", "redirect=example.com", "a mx", "v=spf1", "mx:", "a/33", "include:example.com/24" })
            Throws<FormatException>(() => EmailRecords.BuildSpf([provider], [], "-all"), provider);
        foreach (var address in new[] { "", "1", "203.0.113", "203.0.113.256", "203.0.113.010", "203.0.113.0/33", "203.0.113.0/", "203.0.113.0/24/8", "2001:db8::/129", "[2001:db8::1]", "fe80::1%4", "example.com", "203.0.113.1 +all" })
            Throws<FormatException>(() => EmailRecords.BuildSpf([], [address], "-all"), address);
        foreach (var ending in new[] { "+all", "", "all", "-all +all" })
            Throws<ArgumentException>(() => EmailRecords.BuildSpf([], [], ending), ending);

        // A receiver gives up on a record at its eleventh DNS lookup.
        EmailRecords.BuildSpf(Enumerable.Range(1, 10).Select(number => $"include:s{number}.example.com"), [], "-all");
        Throws<FormatException>(() => EmailRecords.BuildSpf(Enumerable.Range(1, 11).Select(number => $"include:s{number}.example.com"), [], "-all"), "eleven lookups");
    }

    public static void DmarcIsAlwaysValid()
    {
        Equal("v=DMARC1; p=reject; rua=mailto:a@example.com,mailto:b@example.com!10m", EmailRecords.BuildDmarc("reject", "", 100, ["mailto:a@example.com", "b@example.com!10m"], [], "", ""));
        foreach (var address in new[] { "reports", "a@b@example.com", "a@example.com; p=none", "a@example.com,b@example.com", "", "a@", "@example.com" })
            Throws<FormatException>(() => EmailRecords.BuildDmarc("reject", "", 100, [address], [], "", ""), address);
        Throws<ArgumentException>(() => EmailRecords.BuildDmarc("block", "", 100, [], [], "", ""), "policy");
        Throws<ArgumentException>(() => EmailRecords.BuildDmarc("reject", "block", 100, [], [], "", ""), "subdomain policy");
        Throws<ArgumentException>(() => EmailRecords.BuildDmarc("reject", "", 101, [], [], "", ""), "percentage");
        Throws<ArgumentException>(() => EmailRecords.BuildDmarc("reject", "", 100, [], [], "x", ""), "alignment");
    }

    public static void EmailHeadersSayOnlyWhatIsThere()
    {
        var parsed = EmailHeaderParser.Parse(
            """
            From: Accounts <billing@example.com>
            Reply-To: <payments@example.net>
            Return-Path: <bounce@mail.example.com>
            Authentication-Results: mx1.example.org; spf=pass smtp.mailfrom=example.com; dkim=fail header.d=example.com; dmarc=fail (p=REJECT sp=REJECT dis=QUARANTINE) header.from=example.com
            Received: from b.example.org by c.example.org; Mon, 28 Dec 2026 10:05:07 -0800 (PST)
            Received: from a.example.org by b.example.org; Mon, 28 Dec 2026 18:05:00 +0000 (UTC)
            """);
        Equal("SPF DKIM DMARC", string.Join(' ', parsed.Auth.Select(result => result.Protocol)));
        Equal("+7s", parsed.Hops[0].Delay);
        Equal(false, parsed.SenderMismatch);
        Equal(true, parsed.ReplyToMismatch);
        Equal(false, parsed.ReturnPathMismatch);
        Equal("ARC", EmailHeaderParser.Parse("Authentication-Results: mx.example.org; arc=pass (i=1)").Auth.Single().Protocol);
        Equal(true, EmailHeaderParser.Parse("From: a@example.com\nReturn-Path: <b@example.net>").ReturnPathMismatch);
        Equal(false, EmailHeaderParser.Parse("From: a@example.com\nReturn-Path: <>").ReturnPathMismatch);
    }

    public static void UnsignedPdfHasNoSignatures()
    {
        var unsigned = PdfSignatures.Inspect("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\nstartxref\n0\n%%EOF\n"u8.ToArray());
        Equal(0, unsigned.Signatures.Count);
        Equal(false, unsigned.ModifiedAfterLastSignature);
        // A signature it can't check is never reported as no signature.
        foreach (var signature in new[] { "/SubFilter /ETSI.RFC3161", "/SubFilter /adbe.pkcs7.detached", "/ByteRange [0 1 2 3]", "/ByteRange 5 0 R", "/Type /Sig" })
            Throws<InvalidDataException>(() => PdfSignatures.Inspect(System.Text.Encoding.ASCII.GetBytes($"%PDF-1.7\n1 0 obj\n<< {signature} >>\nendobj\n%%EOF")), signature);
        foreach (var other in new[] { "", "hello", "%PDF-1.7\ncut off" })
            Throws<InvalidDataException>(() => PdfSignatures.Inspect(System.Text.Encoding.ASCII.GetBytes(other)), other);
    }

    public static void NumbersComeOutRight()
    {
        Equal("11111111", IntegerBases.Convert("FF", 16, 2));
        Equal("255", IntegerBases.Convert("fF", 16, 10));
        Equal("35", IntegerBases.Convert("Z", 36, 10));
        // Above base 36, capitals are digits of their own.
        Equal("36", IntegerBases.Convert("A", 62, 10));
        Throws<FormatException>(() => IntegerBases.Convert("G", 16, 10), "G");

        foreach (var (value, kelvin, fahrenheit, rankine) in new[] { (100d, 373.15, 212d, 671.67), (0d, 273.15, 32d, 491.67), (-40d, 233.15, -40d, 419.67) })
        {
            var temperatures = Temperatures.Convert(value, "celsius");
            Equal(kelvin, temperatures["kelvin"]);
            Equal(fahrenheit, temperatures["fahrenheit"]);
            Equal(rankine, temperatures["rankine"]);
        }

        // Delisle runs backwards, so colder is a higher number there.
        foreach (var (scale, absoluteZero, colder) in new[]
        {
            ("kelvin", 0d, -0.01), ("celsius", -273.15, -300d), ("fahrenheit", -459.67, -459.68), ("rankine", 0d, -1d),
            ("delisle", 559.725, 559.73), ("newton", -90.1395, -90.14), ("reaumur", -218.52, -218.53), ("romer", -135.90375, -135.91),
        })
        {
            var coldest = Temperatures.Convert(absoluteZero, scale);
            Equal(0d, coldest["kelvin"]);
            Equal(-273.15, coldest["celsius"]);
            var refusal = "";
            try { Temperatures.Convert(colder, scale); }
            catch (ArgumentException exception) { refusal = exception.Message; }
            Equal(FormattableString.Invariant($"Nothing is colder than absolute zero, which is {absoluteZero} on the {scale} scale."), refusal);
        }

        Equal(2026, RomanNumerals.ToArabic(" mmxxvi "));
        Equal(null, RomanNumerals.ToArabic(""));
        Equal(null, RomanNumerals.ToArabic(" "));
    }

    public static void CaseKeepsDigits()
    {
        string Case(string label, string text) => CaseConverter.Convert(text).Single(value => value.Label == label).Value;
        Equal("killerMcpV2ScenarioTest", Case("Camelcase", "killerMCP_v2-scenarioTest"));
        Equal("killer_mcp_v2_scenario_test", Case("Snakecase", "killerMCP_v2-scenarioTest"));
        Equal("SHA256_FILE", Case("Constantcase", "sha256 file"));
        Equal("2024-report", Case("Paramcase", "2024 report"));
        // Vowel signs belong to their letter.
        Equal("हिन्दी_पाठ", Case("Snakecase", "हिन्दी पाठ"));
    }

    public static void ExposureIsNeverShortened()
    {
        foreach (var film in FilmReciprocity.List())
            foreach (var seconds in new[] { 0.001, 0.5, 0.999, 1, 1.5, 30, 600 })
            {
                var result = FilmReciprocity.Calculate(film.Id, seconds);
                Equal(true, result.AdjustedSeconds >= seconds && result.ExtraStops >= 0);
                Equal(result.AdjustedSeconds == seconds, result.NoFailure);
            }
    }

    public static void EntitiesAreDecodedOnce()
    {
        Equal("<div>Tom & Jerry's \"Café\"</div>", HtmlEntities.Unescape("&lt;div&gt;Tom &amp; Jerry&#39;s &quot;Caf&eacute;&quot;&lt;/div&gt;"));
        Equal("&lt;", HtmlEntities.Unescape("&amp;lt;"));
        Equal("€ € © 'x' &unknown; a & b", HtmlEntities.Unescape("&#8364; &#x20AC; &copy; &apos;x&apos; &unknown; a & b"));
    }

    public static void NewestCvesComeFirst()
    {
        // The database lists the oldest first, so the newest are on its last page.
        string Page(int first, int last) => $"{{\"totalResults\":35,\"vulnerabilities\":[{string.Join(',', Enumerable.Range(first, last - first + 1).Select(number =>
            $"{{\"cve\":{{\"id\":\"CVE-2020-{number:0000}\",\"published\":\"2020-01-{Math.Min(number, 31):00}T00:00:00.000\",\"metrics\":{{\"cvssMetricV2\":[{{\"baseSeverity\":\"HIGH\",\"cvssData\":{{\"baseScore\":7.5}}}}]}}}}}}"))}]}}";
        using var client = new HttpClient(new AnsweringHandler(request => (200, request.RequestUri!.Query.Contains("startIndex=25", StringComparison.Ordinal) ? Page(26, 35) : Page(1, 10))));
        var result = CveLookup.LookupAsync($"keyword {Guid.NewGuid():N}", client).GetAwaiter().GetResult();
        Equal(35, result.TotalResults);
        Equal(10, result.Results.Count);
        Equal(true, result.Results.All(cve => string.CompareOrdinal(cve.Id, "CVE-2020-0026") >= 0));
        Equal(true, result.Results.Zip(result.Results.Skip(1)).All(pair => string.CompareOrdinal(pair.First.Published, pair.Second.Published) >= 0));
        Equal("HIGH", result.Results[0].Severity);
    }

    public static void UnregisteredDomainIsNamed()
    {
        using var client = new HttpClient(new AnsweringHandler(request => request.RequestUri!.Host == "data.iana.org"
            ? (200, "{\"services\":[[[\"com\"],[\"https://rdap.example.net/\"]]]}") : (404, "")));
        Throws<KeyNotFoundException>(() => DomainRdapLookup.LookupAsync("free.com", client).GetAwaiter().GetResult(), "404");
    }

    public static void DnsAnswersNameTheirType()
    {
        Equal("MX", new DnsAnswer("example.com", 15, 300, "10 mail.example.com").TypeName);
        Equal("TYPE999", new DnsAnswer("example.com", 999, 300, "").TypeName);
    }

    public static void ScriptCatalogTriesTwice()
    {
        var calls = 0;
        using var client = new HttpClient(new AnsweringHandler(_ => ++calls == 1 ? (503, "") : (200, "{\"A.ps1\":{\"name\":\"A\",\"description\":\"a\"}}")));
        Equal(1, KillerCatalogs.ListScriptsAsync(null, client).GetAwaiter().GetResult().Count);
        using var down = new HttpClient(new AnsweringHandler(_ => (503, "")));
        Throws<InvalidDataException>(() => KillerCatalogs.ListScriptsAsync(null, down).GetAwaiter().GetResult(), "503");
    }

    public static void CommandLineClientsAreNamed()
    {
        foreach (var (agent, name, version) in new[]
        {
            ("curl/8.10.1", "curl", "8.10.1"), ("Wget/1.21.4", "Wget", "1.21.4"), ("python-requests/2.32.3", "Python Requests", "2.32.3"),
            ("Mozilla/5.0 (Windows NT; Windows NT 10.0; en-US) WindowsPowerShell/5.1.26100.2161", "PowerShell", "5.1.26100.2161"),
            ("Mozilla/5.0 (Windows NT 10.0; Microsoft Windows 10.0.26100; en-US) PowerShell/7.5.0", "PowerShell", "7.5.0"),
        })
        {
            var browser = UserAgentParser.Parse(agent).Browser;
            Equal($"{name} {version}", $"{browser.GetValueOrDefault("name")} {browser.GetValueOrDefault("version")}");
        }
    }

    public static void NestedJsonSurvivesCsv()
    {
        using var rows = System.Text.Json.JsonDocument.Parse("[{\"a\":1,\"nested\":{\"x\": true, \"n\":\"é\"},\"list\":[1,\"b\"],\"deep\":[{\"y\":2}]}]");
        Equal("a,nested,list,deep\n1,\"{\"\"x\"\":true,\"\"n\"\":\"\"é\"\"}\",\"1,b\",\"[{\"\"y\"\":2}]\"", JsonCsv.Convert(rows.RootElement));
    }

    public static void MarkdownHasTables()
    {
        var html = MarkdownHtml.Convert("| Host | Role |\n| --- | --- |\n| a | ~~old~~ [x](javascript:alert(1)) |");
        Equal(true, html.Contains("<th>Host</th>", StringComparison.Ordinal) && html.Contains("<td>a</td>", StringComparison.Ordinal) && html.Contains("<del>old</del>", StringComparison.Ordinal));
        Equal(false, html.Contains("javascript", StringComparison.Ordinal));
    }

    public static void MetaTagErrorNamesTheField()
    {
        try { MetaTags.Generate("article", [new("title", "A"), new("author", "B")]); }
        catch (ArgumentException exception)
        {
            Equal(true, exception.Message.Contains("\"author\"", StringComparison.Ordinal) && exception.Message.Contains("article:author", StringComparison.Ordinal));
            return;
        }
        throw new InvalidOperationException("The unknown field was taken.");
    }

    public static void TextToolsReadTheWayPeopleDo()
    {
        Equal(13, TextStatistics.Calculate("Café 🚀\nLine 2").CharacterCount);
        Equal(4, TextStatistics.Calculate("a\r\né").CharacterCount);
        Equal("Sierra Romeo Victor - Zero One", NatoAlphabet.Convert("SRV-01"));
        Equal("context remove remove add add context", string.Join(' ', TextDiff.Compare("1\na\nb\n2", "1\nx\ny\n2").Lines.Select(line => line.Kind)));
    }

    public static void WellKnownPasswordsAreWeak()
    {
        foreach (var password in new[] { "P@ssw0rd123!", "password", "Password1", "Welcome2026!", "Qwerty123", "12345678901234567890", "aaaaaaaaaaaaaaaaaaaa", "abcdefghijklmnop", "Adm1n!!", "letmein" })
        {
            var result = PasswordStrength.Analyze(password);
            Equal(true, result.WellKnown);
            Equal(true, result.Score < 0.25);
            Equal("Instantly", result.CrackDurationFormatted);
        }
        foreach (var password in new[] { "correct horse battery staple", "xK9#mQ2$vL7!", "Secret-garden-lamp-47", "9f86d081884c7d65" })
            Equal(false, PasswordStrength.Analyze(password).WellKnown);
        Equal(false, PasswordStrength.Analyze("").WellKnown);
    }

    private sealed class AnsweringHandler(Func<HttpRequestMessage, (int Status, string Body)> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, body) = answer(request);
            return Task.FromResult(new HttpResponseMessage((System.Net.HttpStatusCode)status) { Content = new StringContent(body) });
        }
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new InvalidOperationException($"Expected {expected}, received {actual}.");
    }

    private static void Throws<T>(Action action, string input) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name} for \"{input}\".");
    }
}
