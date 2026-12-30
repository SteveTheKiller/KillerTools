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

        // Addresses cost no lookup. What an include looks up itself isn't known here.
        Equal(0, EmailRecords.CountSpfLookups(EmailRecords.BuildSpf([], ["203.0.113.45", "2001:db8::1"], "-all")));
        Equal(5, EmailRecords.CountSpfLookups(EmailRecords.BuildSpf(["a", "mx:mail.example.com", "mx/24", "exists:%{i}.spf.example.com", "Microsoft 365"], ["203.0.113.45"], "-all")));
    }

    public static void MathHasRemaindersAndNegativePowers()
    {
        foreach (var (expression, value) in new[]
        {
            ("17 % 5", 2d), ("5.5 % 2", 1.5), ("10 % 4 * 3", 6d), ("2 * 7 % 4", 2d), ("1 + 7 % 4", 4d),
            // The remainder has the sign of the divisor, as on the website.
            ("-17 % 5", 3d), ("17 % -5", -3d),
            ("2^-3", 0.125), ("2^+3", 8d), ("2 ^ - 3 * 8", 1d), ("-2^2", -4d), ("(-2)^-1", -0.5),
        })
            Equal((expression, value), (expression, BoundedMath.Evaluate(expression)));
        foreach (var expression in new[] { "5 % 0", "17 %", "% 5", "2^-13", "2^--13", "0^-1", "2^-(3)", "2^" })
            Throws<FormatException>(() => BoundedMath.Evaluate(expression), expression);
    }

    public static void EmailHopsHaveIpv6AndZoneNames()
    {
        EmailHop Hop(string received) => EmailHeaderParser.Parse("Received: " + received).Hops.Single();
        const string Time = "; Tue, 29 Dec 2026 10:00:05 +0000";
        foreach (var (received, ip) in new[]
        {
            ("from mail.example.org ([2001:db8::1]) by mx.example.com", "2001:db8::1"),
            ("from mail.example.org (mail.example.org [IPv6:2001:db8::1]) by mx.example.com", "2001:db8::1"),
            // Exchange writes both ends in plain parentheses, and the sender's comes first.
            ("from a.example.org (2001:db8:0:1::10) by mx.example.com (2001:db8:0:2::20) with Microsoft SMTP Server", "2001:db8:0:1::10"),
            ("from mail.example.org (mail.example.org [192.0.2.5]) by mx.example.com (2001:db8::2)", "192.0.2.5"),
            ("from mail.example.org (192.0.2.5) by mx.example.com", "192.0.2.5"),
            ("from mail.example.org ([12:30:45]) by mx.example.com (Postfix)", ""),
        })
            Equal((received, ip, "mx.example.com"), (received, Hop(received + Time).Ip, Hop(received + Time).By));

        // Mail programs of the eighties and some of today's write the zone as a name.
        foreach (var (zone, delay) in new[] { ("EST", "+10s"), ("CST", "-3590s"), ("PST", "-10790s"), ("EDT", "+3610s"), ("CDT", "+10s"), ("MST", "-7190s"), ("MDT", "-3590s"), ("PDT", "-7190s"), ("UT", "+18010s"), ("UTC", "+18010s"), ("GMT", "+18010s"), ("+0000", "+18010s"), ("XYZ", "") })
        {
            var parsed = EmailHeaderParser.Parse($"Received: from b.example.org by c.example.org; Wed, 1 Jan 2025 07:00:10 -0500\nReceived: from a.example.org by b.example.org; Wed, 1 Jan 2025 07:00:00 {zone}");
            Equal((zone, delay), (zone, parsed.Hops[0].Delay));
            Equal($"Wed, 1 Jan 2025 07:00:00 {zone}", parsed.Hops[1].Timestamp);
        }
    }

    public static void YamlMergeKeysAreMerged()
    {
        static string Json(string yaml) => System.Text.Json.Nodes.JsonNode.Parse(StructuredTextConverter.YamlToJson(yaml))!.ToJsonString();
        Equal("""{"defaults":{"timeout":30},"service":{"timeout":30,"name":"api"}}""", Json("defaults: &def\n  timeout: 30\nservice:\n  <<: *def\n  name: api\n"));
        // What the mapping says itself wins wherever it stands, and in a list the earlier mapping wins.
        Equal("""{"a":{"x":1,"y":2},"b":{"x":9,"y":2}}""", Json("a: &a {x: 1, y: 2}\nb:\n  x: 9\n  <<: *a\n"));
        Equal("""{"a":{"x":1,"y":2},"b":{"y":2,"x":9}}""", Json("a: &a {x: 1, y: 2}\nb:\n  <<: *a\n  x: 9\n"));
        Equal("""{"a":{"x":1},"b":{"x":2,"y":3},"c":{"x":1,"y":3,"z":4}}""", Json("a: &a {x: 1}\nb: &b {x: 2, y: 3}\nc:\n  <<: [*a, *b]\n  z: 4\n"));
        // One merge can stand on another, and the same alias works as a value.
        Equal("""{"a":{"x":1},"b":{"x":1,"y":2},"c":{"x":1,"y":2},"d":{"x":1}}""", Json("a: &a {x: 1}\nb: &b\n  <<: *a\n  y: 2\nc:\n  <<: *b\nd: *a\n"));
        // In quotes it is a key like any other.
        Equal("{\n  \"<<\": 1\n}", StructuredTextConverter.YamlToJson("\"<<\": 1"));
        Equal(true, StructuredTextConverter.YamlToToml("a: &a {x: 1}\nb: {<<: *a}\n").Contains("x = 1", StringComparison.Ordinal));
        foreach (var yaml in new[] { "a: {<<: 5}", "a: &a [1]\nb: {<<: *a}", "a: *missing", "a: &a [*a]", "a: &a {<<: *a}", "a: {x: 1, x: 2}", "a: &a {x: 1}\nb: {<<: *a, y: 1, y: 2}" })
            Throws<Exception>(() => StructuredTextConverter.YamlToJson(yaml), yaml);

        // Ten lines that would grow into billions stop at the limit, and so do merges stacked the same way.
        var merges = "a0: &a0 {k: [1, 2, 3, 4, 5, 6, 7, 8, 9]}\n" + string.Concat(Enumerable.Range(1, 12).Select(level => $"a{level}: &a{level} {{l: *a{level - 1}, m: *a{level - 1}, <<: *a{level - 1}, n: *a{level - 1}}}\n"));
        // A key that is a list is never the same key twice, so these double at every level.
        var listKeys = "a0: &a0 {? [k] : 1}\n" + string.Concat(Enumerable.Range(1, 40).Select(level => $"a{level}: &a{level} {{<<: [*a{level - 1}, *a{level - 1}]}}\n"));
        var longText = $"a: &a {new string('x', 8_000)}\nb: [{string.Join(", ", Enumerable.Repeat("*a", 1_900))}]\n";
        var started = System.Diagnostics.Stopwatch.StartNew();
        foreach (var (yaml, what) in new[] { (merges, "stacked merges"), (listKeys, "stacked merges of list keys"), (longText, "a long text named many times") })
            Throws<FormatException>(() => StructuredTextConverter.YamlToJson(yaml), what);
        Equal(true, started.Elapsed < TimeSpan.FromSeconds(1));
        // Formatting would replace the names with copies, so it still refuses them.
        Throws<FormatException>(() => StructuredTextConverter.FormatYaml("a: &a {x: 1}\nb: {<<: *a}\n"), "formatting");
    }

    public static void BinaryIsUtf8()
    {
        Equal("11000011 10101001", AsciiBinary.Encode("é"));
        foreach (var text in new[] { "", "Az", "é", "€50", "日本", "😀" }) Equal(text, AsciiBinary.Decode(AsciiBinary.Encode(text)));
        // Bytes that aren't UTF-8 still read one letter each, as they always did.
        Equal("é", AsciiBinary.Decode("11101001"));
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

    public static void SpacesAreNotWords()
    {
        Equal(1, TextStatistics.Calculate(" a ").WordCount);
        Equal(0, TextStatistics.Calculate("\n").WordCount);
        Equal(2, TextStatistics.Calculate("\n").LineCount);
        Equal("STRASSE", CaseConverter.Convert("straße").Single(item => item.Label == "Uppercase").Value);
        Equal("STRASSE", CaseConverter.Convert("straße").Single(item => item.Label == "Constantcase").Value);
    }

    public static void LongNumbersKeepTheirDigits()
    {
        const string json = "{\"a\":12345678901234567890123,\"b\":-98765432109876543210}";
        Equal(json, StructuredJson.Minify(json));
        Equal(json, StructuredJson.Format(json, 0));
        Equal("a: 12345678901234567890123\nb: -98765432109876543210\n", StructuredTextConverter.JsonToYaml(json));
        Equal("{\n  \"a\": 12345678901234567890123\n}", StructuredTextConverter.YamlToJson("a: 12345678901234567890123"));
        Equal("a: 12345678901234567890123\n", StructuredTextConverter.FormatYaml("a:   12345678901234567890123"));
        Equal("a: \"12345678901234567890123\"\n", StructuredTextConverter.JsonToYaml("{\"a\":\"12345678901234567890123\"}"));
        Equal(true, XmlJsonConverter.JsonToXml("{\"a\":{\"_text\":12345678901234567890123}}").Contains(">12345678901234567890123<", StringComparison.Ordinal));
        Equal(true, System.Text.Json.JsonSerializer.Serialize(StructuredJson.Diff("{a:12345678901234567890}", "{a:12345678901234567890}")).Contains("\"children\":[]", StringComparison.Ordinal));
        Equal(true, System.Text.Json.JsonSerializer.Serialize(StructuredJson.Diff("{a:12345678901234567890}", "{a:12345678901234567891}")).Contains("\"oldValue\":12345678901234567890,\"value\":12345678901234567891", StringComparison.Ordinal));
        using var rows = System.Text.Json.JsonDocument.Parse("[{\"id\":12345678901234567890,\"ids\":[12345678901234567890,1234567890123456,1.5]}]");
        Equal("id,ids\n12345678901234567890,\"12345678901234567890,1234567890123456,1.5\"", JsonCsv.Convert(rows.RootElement));
        // A TOML number has 64 bits.
        Throws<FormatException>(() => StructuredTextConverter.JsonToToml(json), "TOML");
    }

    public static void YamlReadsNumbersAndKeysAsYaml12Does()
    {
        Equal("{\n  \"a\": \"1_000\"\n}", StructuredTextConverter.YamlToJson("a: 1_000"));
        Equal("a: 1_000\n", StructuredTextConverter.FormatYaml("a:  1_000"));
        Equal("a: \"1_000\"\n", StructuredTextConverter.JsonToYaml("{\"a\":\"1_000\"}"));
        Equal("{\n  \"a\": null,\n  \"b\": [\n    null\n  ]\n}", StructuredTextConverter.YamlToJson("a: .inf\nb: [.nan]"));
        foreach (var yaml in new[] { "? [a]\n: 1", "? {a: 1}\n: 1" })
        {
            Throws<FormatException>(() => StructuredTextConverter.YamlToJson(yaml), yaml);
            Throws<FormatException>(() => StructuredTextConverter.FormatYaml(yaml), yaml);
        }
    }

    public static void XmlFormattingKeepsEverything()
    {
        Equal("<a>\n  <!-- c -->\n  <b/>\n  <c>x</c>\n</a>", XmlFormatter.Format("<a><!-- c --><b/><c>x</c></a>"));
        Equal("<a>x<!-- c --><b/></a>", XmlFormatter.Format("<a>x<!-- c --><b/></a>"));
        Equal("<?xml-stylesheet href=\"a.xsl\"?>\n<a>\n  <?go now?>\n  <b/>\n</a>", XmlFormatter.Format("<?xml-stylesheet href=\"a.xsl\"?><a><?go now?><b/></a>"));
        Equal("<a>x<?go?></a>", XmlFormatter.Format("<a>x<?go?></a>"));
        Equal("<a>\n  <![CDATA[1 < 2]]>\n</a>", XmlFormatter.Format("<a><![CDATA[1 < 2]]></a>", 2, false));
    }

    public static void ColorNamesAreTheOnesInCss()
    {
        Equal("lightsteelblue", ColorConverter.Convert("#abc").Name);
        var transparent = ColorConverter.Convert("transparent");
        Equal(("#00000000", "transparent"), (transparent.Hex, transparent.Name));
        Equal("#808080", ColorConverter.Convert("grey").Hex);
        Equal("#2f4f4f", ColorConverter.Convert("DarkSlateGrey").Hex);
        Equal("#8fbc8f", ColorConverter.Convert("darkseagreen").Hex);
        foreach (var name in new[] { "activecaption", "buttonhighlight", "0" }) Throws<FormatException>(() => ColorConverter.Convert(name), name);
    }

    public static void SubnetTakesAMask()
    {
        Equal("192.168.1.0/24", Ipv4Tools.CalculateSubnet("192.168.1.1/255.255.255.0").Cidr);
        Equal(0, Ipv4Tools.CalculateSubnet("1.2.3.4/0.0.0.0").PrefixLength);
        Equal(32, Ipv4Tools.CalculateSubnet("1.2.3.4/255.255.255.255").PrefixLength);
        foreach (var wrong in new[] { "1.2.3.4/255.0.255.0", "1.2.3.4/x", "1.2.3.4/", "1.2.3.4/33", "1.2.3.4/-1" })
            Throws<ArgumentException>(() => Ipv4Tools.CalculateSubnet(wrong), wrong);
    }

    public static void UrlsAreReadAsBrowsersDo()
    {
        var mail = UrlParser.Parse("mailto:a@b.c?subject=x");
        Equal(("mailto:", "", "", "a@b.c", "?subject=x"), (mail.Protocol, mail.Hostname, mail.Username, mail.Pathname, mail.Search));
        Equal("+15551234567", UrlParser.Parse("tel:+15551234567").Pathname);
        Equal("xn--mnchen-3ya.de", UrlParser.Parse("https://münchen.de/").Hostname);
        Equal("[2001:db8::1]", UrlParser.Parse("https://[2001:db8::1]:8443/").Hostname);
        Equal(("", "/C:/a.txt"), (UrlParser.Parse("file:///C:/a.txt").Hostname, UrlParser.Parse("file:///C:/a.txt").Pathname));
        foreach (var wrong in new[] { "C:\\a.txt", "example.com", "https://", "" }) Throws<ArgumentException>(() => UrlParser.Parse(wrong), wrong);
    }

    public static void BrowserEnginesAreTheRealOnes()
    {
        static string Engine(string agent) { var engine = UserAgentParser.Parse(agent).Engine; return $"{engine["name"]} {engine["version"]}"; }
        const string webKit = "AppleWebKit/537.36 (KHTML, like Gecko)";
        Equal("Blink 143.0.0.0", Engine($"Mozilla/5.0 (Linux; Android 10; K) {webKit} Chrome/143.0.0.0 Mobile Safari/537.36"));
        Equal("Blink 143.0.0.0", Engine($"Mozilla/5.0 (Windows NT 10.0; Win64; x64) {webKit} Chrome/143.0.0.0 Safari/537.36 OPR/125.0.0.0"));
        Equal("Blink 143.0.0.0", Engine($"Mozilla/5.0 (Windows NT 10.0; Win64; x64) {webKit} Chrome/143.0.0.0 Safari/537.36 Edg/143.0.3650.80"));
        Equal("EdgeHTML 18.19045", Engine($"Mozilla/5.0 (Windows NT 10.0; Win64; x64) {webKit} Chrome/64.0.3282.140 Safari/537.36 Edge/18.19045"));
        Equal("WebKit 605.1.15", Engine("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/143.0.0.0 Mobile/15E148 Safari/604.1"));
        Equal("Presto 2.12.388", Engine("Opera/9.80 (Windows NT 6.1; WOW64) Presto/2.12.388 Version/12.18"));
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

    public static void LongCrackTimesAreOneRoundedUnit()
    {
        static string Time(double seconds) => PasswordStrength.Analyze("ab", 26 * 26 / seconds).CrackDurationFormatted;
        const double millennium = 31_536_000_000;
        Equal("1 millennium, 5 centuries", Time(millennium * 1.5001));
        Equal("15,091 millennia, 3 centuries", PasswordStrength.Analyze("Kv7#Lq2$wZ9!").CrackDurationFormatted);
        // Past 2^53 seconds a remainder would be made up.
        Equal("1,230,000 millennia", Time(millennium * 1_234_567.8));
        Equal("5.01 × 10^51 millennia", Time(millennium * 5.00641650247645e51));
        Equal("1 × 10^13 millennia", Time(millennium * 9.999e12));
        Equal("more than 10^100 millennia", PasswordStrength.Analyze(new string('x', 9) + new string('Q', 700)).CrackDurationFormatted);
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
