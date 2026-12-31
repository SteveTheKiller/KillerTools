using System.Security.Cryptography.X509Certificates;
using KillerTools.Engine.Math;
using KillerTools.Engine.Numbers;
using KillerTools.Engine.Text;
using KillerTools.Engine.Documents;
using KillerTools.Engine.SystemTools;
using KillerTools.Engine.Photography;
using KillerTools.Engine.Network;
using KillerTools.Engine.Reference;
using KillerTools.Engine.Security;
using KillerTools.Engine.Web;

var checks = new (string Name, Action Run)[]
{
    ("JSON parser refuses nested arrays", StructuredJsonDepthChecks.RejectsNestedArrays),
    ("JSON parser refuses nested objects", StructuredJsonDepthChecks.RejectsNestedObjects),
    ("JSON parser preserves boundary and siblings", StructuredJsonDepthChecks.PreservesBoundaryAndSiblingDepth),
    ("JSON parser preserves shallow and wide reports", StructuredJsonDepthChecks.PreservesShallowAndWideReports),
    ("YAML alias expansion is bounded", CheckYamlExpansion),
    ("XML entities are prohibited", CheckXmlEntities),
    ("XML output is bounded", CheckXmlOutput),
    ("PDF offline trust", CheckPdfOfflineTrust),
    ("PDF appended bytes are reported", CheckPdfAppended),
    ("PDF signature count is bounded", CheckPdfSignatureCount),
    ("PDF repeated ranges reuse verification", CheckPdfRepeatedRanges),
    ("text statistics", CheckTextStatistics),
    ("Unicode entities", CheckUnicodeEntities),
    ("percentages", CheckPercentages),
    ("text conversions", CheckTextConversions),
    ("FIGlet text", CheckAsciiArt),
    ("emoji search", CheckEmojiSearch),
    ("SQL formatting from a small stack", CheckSqlSmallStack),
    ("SQL formatting", CheckSqlFormatting),
    ("SQL nesting is bounded", CheckSqlNesting),
    ("PDF signature inspection", CheckPdfSignatures),
    ("an unsigned PDF has no signatures", UtilityAnswerChecks.UnsignedPdfHasNoSignatures),
    ("case conversions", CheckCaseConversions),
    ("case conversions keep digits", UtilityAnswerChecks.CaseKeepsDigits),
    ("bases, temperatures and Roman numerals", UtilityAnswerChecks.NumbersComeOutRight),
    ("Lorem Ipsum generation", CheckLoremIpsum),
    ("date time conversions", CheckDateTimeConversions),
    ("HTML entities and text diff", CheckHtmlAndDiff),
    ("Markdown conversion", CheckMarkdown),
    ("Markdown escapes HTML and unsafe links", CheckMarkdownSafety),
    ("IP network calculations", CheckNetworkCalculations),
    ("DNS lookup", CheckDnsLookup),
    ("DNS propagation", CheckDnsPropagation),
    ("IP address lookup", CheckIpAddressLookup),
    ("internet speed test", InternetSpeedTestChecks.Run),
    ("RDAP lookup", CheckRdapLookup),
    ("CVE lookup", CheckCveLookup),
    ("the newest CVEs come first", UtilityAnswerChecks.NewestCvesComeFirst),
    // The engine keeps answers for a few minutes, so this one comes before the shared answers, where the database has nothing.
    ("a GitHub advisory number brings its CVE", CveSearchChecks.AdvisoryNumberBringsItsCve),
    ("GitHub advisories as on the website", CveSearchChecks.SharedAnswersFromGitHub),
    ("a GitHub advisory without a CVE number", CveSearchChecks.AdvisoryWithoutCveNumber),
    ("a CVE in both sources is shown once", CveSearchChecks.SameCveIsShownOnce),
    ("an owner and repository need no search", CveSearchChecks.OwnerAndRepositoryNeedNoSearch),
    ("a CVE number asks GitHub only when it is missing", CveSearchChecks.NamedCveAsksGitHubOnlyWhenMissing),
    ("GitHub's limit is named", CveSearchChecks.GitHubLimitIsNamed),
    ("one CVE source down leaves the other", CveSearchChecks.OneSourceDownLeavesTheOther),
    ("GitHub is asked anonymously", CveSearchChecks.GitHubIsAskedAnonymously),
    ("an unregistered domain is named", UtilityAnswerChecks.UnregisteredDomainIsNamed),
    ("DNS answers name their type", UtilityAnswerChecks.DnsAnswersNameTheirType),
    ("the script catalog tries twice", UtilityAnswerChecks.ScriptCatalogTriesTwice),
    ("command line clients are named", UtilityAnswerChecks.CommandLineClientsAreNamed),
    ("URL and CSV conversions", CheckUrlAndCsv),
    ("user agent parsing", CheckUserAgentParsing),
    ("phone number parsing", CheckPhoneNumberParsing),
    ("color conversion", CheckColorConversion),
    ("MAC vendor lookup", CheckMacVendorLookup),
    ("QR code generation", CheckQrCodes),
    ("JSON5 formatting and diff", CheckStructuredJson),
    ("XML and JSON conversion", CheckXmlJson),
    ("YAML and TOML conversion", CheckYamlToml),
    ("TOML dates and times", CheckTomlDates),
    ("YAML output keeps line endings", CheckYamlLineEndings),
    ("YAML output keeps unusual text", CheckYamlUnusualText),
    ("meta tag generation", CheckMetaTags),
    ("GIF search", CheckGifSearch),
    ("cron descriptions", CheckCronDescriptions),
    ("email records", CheckEmailRecords),
    ("SPF records are always valid", UtilityAnswerChecks.SpfIsAlwaysValid),
    ("DMARC records are always valid", UtilityAnswerChecks.DmarcIsAlwaysValid),
    ("email headers", CheckEmailHeaders),
    ("email headers say only what is there", UtilityAnswerChecks.EmailHeadersSayOnlyWhatIsThere),
    ("email hops have IPv6 and zone names", UtilityAnswerChecks.EmailHopsHaveIpv6AndZoneNames),
    ("math has remainders and negative powers", UtilityAnswerChecks.MathHasRemaindersAndNegativePowers),
    ("YAML merge keys are merged", UtilityAnswerChecks.YamlMergeKeysAreMerged),
    ("binary text is UTF-8", UtilityAnswerChecks.BinaryIsUtf8),
    ("safe regular expressions", CheckSafeRegex),
    ("HTTP status lookup", CheckHttpStatusLookup),
    ("port and protocol lookup", CheckPortProtocolLookup),
    ("Microsoft reference lookups", CheckMicrosoftReferenceLookups),
    ("group policy lookup", CheckGroupPolicyLookup),
    ("reference translations", CheckReferenceTranslations),
    ("Killer module and script catalogs", CheckKillerCatalogs),
    ("PowerShell Builder catalog", CheckPowerShellBuilder),
    ("PowerShell Builder doubles every single quote", CheckPowerShellBuilderQuotes),
    ("portable utilities", CheckPortableUtilities),
    ("bounded Base64 files", CheckBase64Files),
    ("one-time passwords", CheckOtp),
    ("identifier generators", CheckIdentifierGenerators),
    ("JWT decoding", CheckJwt),
    ("RSA key generation", CheckRsa),
    ("private text hashes", CheckTextHashes),
    ("CryptoJS text encryption", CheckCryptoJsText),
    ("bcrypt", CheckBcrypt),
    ("password strength", CheckPasswordStrength),
    ("well-known passwords are weak", UtilityAnswerChecks.WellKnownPasswordsAreWeak),
    ("long crack times are one rounded unit", UtilityAnswerChecks.LongCrackTimesAreOneRoundedUnit),
    ("nested JSON survives CSV", UtilityAnswerChecks.NestedJsonSurvivesCsv),
    ("Markdown has tables", UtilityAnswerChecks.MarkdownHasTables),
    ("a meta tag error names the field", UtilityAnswerChecks.MetaTagErrorNamesTheField),
    ("text tools read the way people do", UtilityAnswerChecks.TextToolsReadTheWayPeopleDo),
    ("spaces are not words", UtilityAnswerChecks.SpacesAreNotWords),
    ("long numbers keep their digits", UtilityAnswerChecks.LongNumbersKeepTheirDigits),
    ("YAML 1.2 numbers and keys", UtilityAnswerChecks.YamlReadsNumbersAndKeysAsYaml12Does),
    ("XML formatting keeps everything", UtilityAnswerChecks.XmlFormattingKeepsEverything),
    ("color names are the ones in CSS", UtilityAnswerChecks.ColorNamesAreTheOnesInCss),
    ("a subnet takes a mask", UtilityAnswerChecks.SubnetTakesAMask),
    ("URLs are read as browsers do", UtilityAnswerChecks.UrlsAreReadAsBrowsersDo),
    ("browser engines are the real ones", UtilityAnswerChecks.BrowserEnginesAreTheRealOnes),
    ("password generation", CheckPasswordGeneration),
    ("BIP39", CheckBip39),
    ("bounded math", CheckBoundedMath),
    ("film reciprocity", CheckFilmReciprocity),
    ("an exposure is never shortened", UtilityAnswerChecks.ExposureIsNeverShortened),
    ("HTML entities are decoded once", UtilityAnswerChecks.EntitiesAreDecodedOnce),
    ("film development", CheckFilmDevelopment),
};

foreach (var check in checks)
{
    if (args.Length > 0 && !args.Contains(check.Name)) continue;
    check.Run();
    Console.WriteLine($"PASS {check.Name}");
}

static void CheckPdfRepeatedRanges()
{
    var pdf = SignedPdf(500_000);
    var text = System.Text.Encoding.ASCII.GetString(pdf);
    var range = System.Text.RegularExpressions.Regex.Match(text, @"/ByteRange\s*\[[^\]]+\]").Value;
    var repeated = System.Text.Encoding.ASCII.GetBytes(text + string.Concat(Enumerable.Repeat(range, 31)));
    var allocated = GC.GetAllocatedBytesForCurrentThread();
    var result = PdfSignatures.Inspect(repeated);
    Equal(32, result.Signatures.Count);
    Equal(true, result.Signatures.All(signature => signature.Integrity));
    var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
    Equal(true, bytes < 16_000_000);
    Console.WriteLine($"PDF repeated range allocation: {bytes} bytes");
}

static void CheckPdfSignatureCount()
{
    var pdf = System.Text.Encoding.ASCII.GetBytes("/SubFilter /adbe.pkcs7.detached\n" + string.Concat(Enumerable.Repeat("/ByteRange [0 1 3 0]\n", 10_000)));
    var started = System.Diagnostics.Stopwatch.StartNew();
    try
    {
        PdfSignatures.Inspect(pdf);
        throw new InvalidOperationException("Expected the signature count limit.");
    }
    catch (InvalidDataException exception)
    {
        Equal("PDF exceeds 32 signature limit", exception.Message);
    }
    Equal(true, started.Elapsed < TimeSpan.FromSeconds(1));
}

static void CheckPdfAppended()
{
    var pdf = SignedPdf();
    var original = PdfSignatures.Inspect(pdf);
    Equal(true, original.Signatures.Single().Integrity);
    var appended = PdfSignatures.Inspect([.. pdf, .. "\nunsigned update"u8.ToArray()]);
    Equal(true, appended.Signatures.Single().Integrity);
    Equal(false, appended.Signatures.Single().Verified);
    Equal(false, appended.Signatures.Single().CoversWholeDocument);
    Equal(true, appended.ModifiedAfterLastSignature);
    Equal(true, original.Signatures.Single().CoversWholeDocument);
    Equal(false, original.ModifiedAfterLastSignature);
    var incremental = PdfSignatures.Inspect(SignedPdf(previous: pdf));
    Equal(2, incremental.Signatures.Count);
    Equal(true, incremental.Signatures.All(signature => signature.Integrity));
    Equal(false, incremental.Signatures[0].CoversWholeDocument);
    Equal(true, incremental.Signatures[1].CoversWholeDocument);
    Equal(false, incremental.ModifiedAfterLastSignature);
    pdf[0] = (byte)'!';
    Equal(false, PdfSignatures.Inspect(pdf).Signatures.Single().Integrity);
}

static void CheckPdfOfflineTrust()
{
    using var rootKey = System.Security.Cryptography.RSA.Create(2048);
    var rootRequest = new CertificateRequest("CN=Fixture root", rootKey, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
    rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
    rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
    var now = DateTimeOffset.UtcNow;
    using var root = rootRequest.CreateSelfSigned(now.AddDays(-2), now.AddDays(2));
    using var leafKey = System.Security.Cryptography.RSA.Create(2048);
    var leafRequest = new CertificateRequest("CN=Signer", leafKey, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
    using var leaf = leafRequest.Create(root, now.AddDays(-1), now.AddDays(1), [1]);
    using var signingLeaf = leaf.CopyWithPrivateKey(leafKey);
    var pdf = SignedPdf(signingCertificate: signingLeaf);
    var untrusted = PdfSignatures.Inspect(pdf).Signatures.Single();
    Equal(false, untrusted.Authenticity);
    var trusted = PdfSignatures.Inspect(pdf, new X509Certificate2Collection(root)).Signatures.Single();
    Equal(true, trusted.Authenticity);
    Equal("unknown", trusted.RevocationStatus);
    Equal(false, trusted.Verified);
    using var policy = PdfSignatures.CreateLocalChain(null);
    Equal(true, policy.ChainPolicy.DisableCertificateDownloads);
    Equal(X509RevocationMode.Offline, policy.ChainPolicy.RevocationMode);
}

static byte[] SignedPdf(int padding = 0, byte[]? previous = null, X509Certificate2? signingCertificate = null)
{
    using var key = System.Security.Cryptography.RSA.Create(2048);
    var request = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=PDF fixture, OU=First, OU=Second", key, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
    using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    const int capacity = 8192;
    var prefix = (previous is null ? "" : System.Text.Encoding.ASCII.GetString(previous)) + "%PDF-1.7\n/SubFilter /adbe.pkcs7.detached\n/ByteRange [0000000000 1111111111 2222222222 3333333333]\n/Contents ";
    var suffix = new string(' ', padding) + "\n%%EOF";
    var secondOffset = prefix.Length + capacity + 2;
    prefix = prefix.Replace("1111111111", prefix.Length.ToString("D10")).Replace("2222222222", secondOffset.ToString("D10")).Replace("3333333333", suffix.Length.ToString("D10"));
    var signed = System.Text.Encoding.ASCII.GetBytes(prefix + suffix);
    var cms = new System.Security.Cryptography.Pkcs.SignedCms(new System.Security.Cryptography.Pkcs.ContentInfo(signed), true);
    var signer = new System.Security.Cryptography.Pkcs.CmsSigner(signingCertificate ?? certificate) { IncludeOption = X509IncludeOption.EndCertOnly };
    signer.SignedAttributes.Add(new System.Security.Cryptography.Pkcs.Pkcs9SigningTime(DateTime.UtcNow));
    cms.ComputeSignature(signer);
    var hex = Convert.ToHexString(cms.Encode()).PadRight(capacity, '0');
    return System.Text.Encoding.ASCII.GetBytes(prefix + "<" + hex + ">" + suffix);
}

static void CheckXmlOutput()
{
    var xml = "<root>" + string.Concat(Enumerable.Repeat("<item/>", 2000)) + "</root>";
    Throws<FormatException>(() => XmlJsonConverter.XmlToJson(xml));
    Throws<FormatException>(() => XmlFormatter.Format(xml, 10));
    Throws<FormatException>(() => XmlJsonConverter.JsonToXml("{root:{_text:'" + new string('&', 4000) + "'}}"));
}

static void CheckXmlEntities()
{
    foreach (var xml in new[]
    {
        "<!DOCTYPE root [<!ENTITY a 'expanded'><!ENTITY b '&a;&a;&a;'>]><root>&b;</root>",
        "<!DOCTYPE root [<!ENTITY a SYSTEM 'file:///does-not-exist'>]><root>&a;</root>",
    })
    {
        Throws<System.Xml.XmlException>(() => XmlJsonConverter.XmlToJson(xml));
        Throws<System.Xml.XmlException>(() => XmlFormatter.Format(xml));
    }
}

static void CheckYamlExpansion()
{
    var yaml = "a: &a [one, two, three]\n";
    for (var level = 1; level <= 9; level++)
    {
        var previous = (char)('a' + level - 1);
        var current = (char)('a' + level);
        yaml += $"{current}: &{current} [*{previous}, *{previous}, *{previous}]\n";
    }
    var started = System.Diagnostics.Stopwatch.StartNew();
    var allocated = GC.GetAllocatedBytesForCurrentThread();
    Throws<FormatException>(() => StructuredTextConverter.YamlToJson(yaml));
    Throws<FormatException>(() => StructuredTextConverter.FormatYaml(yaml));
    Equal(true, started.Elapsed < TimeSpan.FromSeconds(1));
    var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
    Equal(true, bytes < 4_000_000);
    Console.WriteLine($"YAML refusal: {started.Elapsed.TotalMilliseconds:F1} ms, {bytes} bytes allocated");
}

static void CheckLoremIpsum()
{
    Equal("Lorem ipsum dolor sit amet, consectetur adipiscing elit.", LoremIpsum.Generate(1, 1, 4));
    Equal("<p>Lorem ipsum dolor sit amet, consectetur adipiscing elit.</p>", LoremIpsum.Generate(1, 1, 4, true, true));
    Throws<ArgumentOutOfRangeException>(() => LoremIpsum.Generate(11));
    // The three limits are easy to take for the length of the whole text, so each refusal says what it counts.
    foreach (var (words, refused) in new (string, Action)[]
    {
        ("wordCount is the number of words in each sentence, from 1 to 20.", () => LoremIpsum.Generate(wordCount: 25)),
        ("sentencesPerParagraph is the number of sentences in each paragraph, from 1 to 10.", () => LoremIpsum.Generate(sentencesPerParagraph: 11)),
        ("paragraphCount is the number of paragraphs, from 1 to 10.", () => LoremIpsum.Generate(0)),
    })
    {
        var message = "";
        try { refused(); } catch (ArgumentOutOfRangeException exception) { message = exception.Message; }
        Equal(true, message.StartsWith(words, StringComparison.Ordinal));
    }
}

static void CheckAsciiArt()
{
    Equal("  _   _ _ \n | | | (_)\n | |_| | |\n |  _  | |\n |_| |_|_|\n          ", AsciiArt.Draw("Hi"));
    Equal("Ⓚⓘⓛⓛⓔⓡ", AsciiArt.Draw("Killer", "Circle", 20));
    Equal(332, AsciiArt.FontNames().Count);
    foreach (var font in AsciiArt.FontNames().Where(name => name.All(character => char.IsAsciiLetterOrDigit(character) || character is ' ' or '-' or '_' or '\'')))
        Equal(true, AsciiArt.Draw("Ab1", font, 200).Length > 0);
    Throws<ArgumentException>(() => AsciiArt.Draw("test", "../font"));
    Throws<ArgumentOutOfRangeException>(() => AsciiArt.Draw("test", "Standard", 19));
}

static void CheckEmojiSearch()
{
    var face = EmojiSearch.Search("grinning face", 1).Single();
    Equal("😀", face.Emoji);
    Equal("grinning face", face.Name);
    Equal("U+1F600", EmojiSearch.Search("U+1F600", 1).Single().CodePoint);
    Equal("🏴󠁧󠁢󠁷󠁬󠁳󠁿", EmojiSearch.Search("welsh", 1).Single().Emoji);
    Equal(3, EmojiSearch.Search("flag", 3).Count);
    Throws<ArgumentOutOfRangeException>(() => EmojiSearch.Search("", 10));
    Throws<ArgumentOutOfRangeException>(() => EmojiSearch.Search("face", 31));
}

static void CheckSqlFormatting()
{
    Equal("SELECT\n  a,\n  b\nFROM\n  t\nWHERE\n  x = 1", SqlFormatter.Format("select a,b from t where x=1"));
    Equal("select\n  id,\n  name\nfrom\n  users\nwhere\n  active = true\norder by\n  name", SqlFormatter.Format("select id,name from users where active=true order by name", "postgresql", "lower"));
    Equal("   select a,\n          b\n     from t\n    where x = 1", SqlFormatter.Format("select a,b from t where x=1", "mysql", "preserve", "tabularRight", true));
    Throws<ArgumentException>(() => SqlFormatter.Format("select 1", "unknown"));
    Throws<ArgumentOutOfRangeException>(() => SqlFormatter.Format(new string('x', 4097)));

    // The whole accepted length formats, not only short statements.
    var columns = "select " + string.Join(",", Enumerable.Range(0, 2000).Select(index => $"c{index}"));
    columns = columns[..columns.LastIndexOf(',', 4080)] + " from t";
    var formatted = SqlFormatter.Format(columns);
    Equal(true, formatted.StartsWith("SELECT\n  c0,\n  c1,\n", StringComparison.Ordinal));
    Equal(columns.Count(character => character == ',') + 1, formatted.Split('\n').Count(line => line.StartsWith("  c", StringComparison.Ordinal)));
}

static void CheckSqlNesting()
{
    // Deep nesting is refused with an error the caller can catch, and the formatter keeps working afterward.
    foreach (var count in new[] { 60, 4096 })
    {
        string? refusal = null;
        try { SqlFormatter.Format(new string('(', count)); }
        catch (Exception exception) { refusal = exception.GetType().Name; }
        Equal(true, refusal is not null);
        Equal("SELECT\n  a", SqlFormatter.Format("select a"));
    }
}

static void CheckSqlSmallStack()
{
    // Runs before any other SQL check, so the formatter itself is also built from this small stack.
    var sql = "select " + string.Concat(Enumerable.Repeat("case when 1=1 then ", 10)) + "1" + string.Concat(Enumerable.Repeat(" end", 10));
    var formatted = string.Empty;
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try { formatted = SqlFormatter.Format(sql, useTabs: true); }
        catch (Exception exception) { failure = exception; }
    }, 128 * 1024);
    thread.Start();
    thread.Join();
    Equal(null, failure?.Message);
    Equal(true, formatted.StartsWith("SELECT\n", StringComparison.Ordinal));
    Equal("SELECT\n  a", SqlFormatter.Format("select a"));
}

static void CheckPdfSignatures()
{
    var path = Path.Combine(Path.GetTempPath(), $"killertools-pdf-limit-{Guid.NewGuid():N}.pdf");
    try
    {
        using (var stream = File.Create(path)) stream.SetLength(8_000_001);
        Throws<InvalidDataException>(() => PdfSignatures.Inspect(path));
    }
    finally { File.Delete(path); }
    // A PDF that is not there is missing, not too large.
    Throws<FileNotFoundException>(() => PdfSignatures.Inspect(path));
}

static void CheckDateTimeConversions()
{
    var value = DateTimeConverter.Convert("0", "unix_seconds");
    Equal("0", value.UnixSeconds);
    Equal("0", value.TimestampMs);
    Equal(new string('0', 24), value.MongoObjectId);
    Equal("0", DateTimeConverter.Convert(value.MongoObjectId, "mongo_object_id").UnixSeconds);
    Equal("", DateTimeConverter.Convert("-1", "unix_seconds").MongoObjectId);
    Throws<FormatException>(() => DateTimeConverter.Convert("00000000invalidsuffix000", "mongo_object_id"));
    Equal("25569", value.Excel);
}

static void CheckUserAgentParsing()
{
    var chrome = UserAgentParser.Parse("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
    Equal("Chrome", chrome.Browser["name"]);
    Equal("120.0.0.0", chrome.Browser["version"]);
    Equal("Blink", chrome.Engine["name"]);
    Equal("Windows", chrome.Os["name"]);
    Equal("amd64", chrome.Cpu["architecture"]);
    Equal("8.5.0", UserAgentParser.Parse("curl/8.5.0").Browser["version"]);
}

static void CheckPhoneNumberParsing()
{
    var us = PhoneNumberParser.Parse("+1 415 555 2671");
    Equal("US", us.CountryCode);
    Equal("United States", us.Country);
    Equal("+1", us.CallingCode);
    Equal(true, us.IsValid);
    Equal("FIXED_LINE_OR_MOBILE", us.Type);
    Equal("+14155552671", us.E164);
    Equal("+1 415 555 2671", us.International);
    Equal("tel:+14155552671", us.Rfc3966);

    var uk = PhoneNumberParser.Parse("020 7946 0018", "GB");
    Equal("GB", uk.CountryCode);
    Equal("+442079460018", uk.E164);
    Throws<ArgumentException>(() => PhoneNumberParser.Parse("020 7946 0018", "ZZ"));
}

static void CheckColorConversion()
{
    var green = ColorConverter.Convert("#1ea54c");
    Equal("rgb(30, 165, 76)", green.Rgb);
    Equal("#1ea54c", green.Hex);
    Equal("rebeccapurple", ColorConverter.Convert("rebeccapurple").Name);
    Equal("#ff0000", ColorConverter.Convert("device-cmyk(0% 100% 100% 0%)").Hex);
    Throws<FormatException>(() => ColorConverter.Convert("not-a-color"));

    for (var alpha = 0; alpha < 255; alpha++)
    {
        var color = ColorConverter.Convert($"#112233{alpha:x2}");
        Equal($"#112233{alpha:x2}", color.Hex);
        // The other notations carry the same alpha.
        Equal(color.Hex, ColorConverter.Convert(color.Rgb).Hex);
    }
    Equal("#112233", ColorConverter.Convert("#112233ff").Hex);
    Equal("rgba(17, 34, 51, 0.267)", ColorConverter.Convert("#11223344").Rgb);
    Equal("rgba(17, 34, 51, 0.5)", ColorConverter.Convert("#11223380").Rgb);
}

static void CheckMacVendorLookup()
{
    var cisco = MacVendorLookup.Lookup("00:00:0c:12:34:56");
    Equal("00000C", cisco.Prefix);
    Equal(true, cisco.Details?.StartsWith("Cisco Systems, Inc", StringComparison.Ordinal));
    Equal(null, MacVendorLookup.Lookup("02:00:00:00:00:00").Details);
    Equal(null, cisco.Note);
    // The second lowest bit of the first byte marks an address the device gave itself, so no maker can be found for it.
    foreach (var address in new[] { "02:00:00:00:00:00", "DA-A1-19-00-00-01", "fe0000", "3E00.0000.0001", "76:00:00:00:00:00" })
        Equal((address, true), (address, MacVendorLookup.Lookup(address).Note?.Contains("private", StringComparison.Ordinal) is true));
    // An unlisted maker, a group of devices and a listed prefix with that bit set are not private addresses.
    Equal(null, MacVendorLookup.Lookup("FC:FF:FF:00:00:01").Note);
    Equal(null, MacVendorLookup.Lookup("33:33:00:00:00:01").Note);
    Equal(null, MacVendorLookup.Lookup("AA:00:04:00:00:01").Note);
    Throws<FormatException>(() => MacVendorLookup.Lookup("00:00:0"));
}

static void CheckQrCodes()
{
    Equal("WIFI:S:Example;T:WPA;P:sec\\;ret;H:true;", QrCodes.BuildWifiText(new WifiQrOptions("Example", "sec;ret", "WPA", null, true, false, "", null)));
    Equal("", QrCodes.BuildWifiText(new WifiQrOptions("Example", "secret", "WPA2-EAP", "PEAP", false, false, "", null)));
    var svg = QrCodes.GenerateSvg("https://killertools.net", "#112233", "#fefefe", "high");
    Equal(true, svg.StartsWith("<svg", StringComparison.Ordinal));
    Equal(true, svg.Contains("width=\"256\"", StringComparison.Ordinal));
    Equal(true, svg.Contains("#112233", StringComparison.Ordinal));
}

static void CheckCaseConversions()
{
    var values = CaseConverter.Convert("hello world");
    Equal(14, values.Count);
    Equal("helloWorld", values.Single(value => value.Label == "Camelcase").Value);
    Equal("Hello-World", values.Single(value => value.Label == "Headercase").Value);
}

static void CheckGroupPolicyLookup()
{
    Equal(438, GroupPolicyLookup.Count);
    var policies = GroupPolicyLookup.Search("", int.MaxValue);
    Equal("", string.Join(", ", policies.Where(policy => !policy.Registry.StartsWith("N/A", StringComparison.OrdinalIgnoreCase)).GroupBy(policy => policy.Registry, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key)));

    // Hibernation and standby are two settings, and neither may carry the other's registry value.
    Equal(@"HKLM\System\CurrentControlSet\Control\Power\HibernateEnabled", policies.Single(policy => policy.Name == "Enable hibernation").Registry);
    Equal("Allow standby states (S1-S3) when sleeping (plugged in)", policies.Single(policy => policy.Registry.Contains("abfc2519-3608-4c2a-94ea-171b0ed546ab", StringComparison.OrdinalIgnoreCase)).Name);

    // 0 shows file extensions and 1 hides them.
    Equal("0", policies.Single(policy => policy.Registry.EndsWith(@"\HideFileExt", StringComparison.Ordinal)).RecommendedValue);

    // These values have a direction or a bit mask, so a wrong one does the opposite of what the row says.
    foreach (var (value, recommended) in new[]
    {
        (@"\MSV1_0\RestrictReceivingNTLMTraffic", "2 (Deny all accounts)"),
        (@"\System\ConsentPromptBehaviorAdmin", "2 (Prompt for consent on the secure desktop)"),
        (@"\MSV1_0\NTLMMinClientSec", "537395200"),
        (@"\MSV1_0\NTLMMinServerSec", "537395200"),
        (@"\Kerberos\Parameters\SupportedEncryptionTypes", "2147483640"),
        (@"\Ole\LegacyImpersonationLevel", "2"),
        (@"\DNSClient\EnableMDNS", "0"),
        (@"\DNSClient\EnableNetbios", "0 (Disable NetBIOS name resolution)"),
        (@"\WebClient\Start", "4"),
        // Microsoft strongly discourages 1, it gives every user administrator rights.
        (@"\Windows\Installer\AlwaysInstallElevated", "0"),
        // 1 switches Defender's real-time protection off.
        (@"\Real-Time Protection\DisableRealtimeMonitoring", "0"),
        // 1 lets a web page's script install software without asking.
        (@"\Windows\Installer\SafeForScripting", "0"),
        // The client and the domain controller each have their own signing policy.
        (@"\ldap\LDAPClientIntegrity", "Require signing (2)"),
        (@"\NTDS\Parameters\LDAPServerIntegrity", "Require signing (2)"),
        // 1 is required diagnostic data, and 0 turns it off, on Enterprise only.
        (@"\DataCollection\AllowTelemetry", "1"),
        // The value names are in word16.admx (5568.1000) and AppHVSI.admx (Windows 11 23H2 V2).
        (@"\Office\16.0\Word\Security\VBAWarnings", "4"),
        (@"\AppHVSI\AllowAppHVSI_ProviderSet", "1"),
        (@"\AppHVSI\AppHVSIClipboardSettings", "0"),
        (@"\AppHVSI\AppHVSIPrintingSettings", "0"),
    })
    {
        Equal((value, recommended), (value, policies.SingleOrDefault(policy => policy.Registry.EndsWith(value, StringComparison.Ordinal))?.RecommendedValue ?? "missing"));
    }

    // The rule IDs in Microsoft's attack surface reduction reference.
    foreach (var (name, id) in new[]
    {
        ("Block Office Applications from Creating Child Processes", "D4F940AB-401B-4EFC-AADC-AD5F3C50688A"),
        ("Block Credential Stealing from Windows Local Security Authority Process", "9E6C4E1F-7D60-472F-BA1A-A39EF669E4B2"),
        ("Block JavaScript and VBScript from Launching Downloaded Executables", "D3E037E1-3EB8-44C8-A917-57927947596D"),
        ("Block Office Applications from Creating Executable Content", "3B576869-A4EC-4529-8536-B80A7769E899"),
        ("Block Execution of Potentially Obfuscated Scripts", "5BEB7EFE-FD9A-4556-801D-275E5FFC04CC"),
    })
    {
        Equal(id, policies.Single(policy => policy.Name == name).Registry.Split('\\')[^1]);
    }

    foreach (var locale in ReferenceTranslations.SupportedLocales)
    {
        Equal((locale, false), (locale, ReferenceTranslations.Translate("group-policy-reference", locale, "Hardened UNC Paths") == "Hardened UNC Paths"));
    }
    Equal("Minimum Password Length", GroupPolicyLookup.Search("minimum password length", 1)[0].Name);
    Equal("Độ dài mật khẩu tối thiểu", ReferenceTranslations.Translate("group-policy-reference", "vi", "Minimum Password Length"));
}

static void CheckReferenceTranslations()
{
    string[] expectedLocales = ["bn", "cs", "de", "es", "fr", "hu", "it", "ja", "kk", "no", "pl", "pt", "ru", "tr", "uk", "vi", "zh", "zh-TW", "sl", "sv", "ko", "ar", "he", "fa", "ur", "hi", "id", "nl", "th"];
    Equal(true, expectedLocales.SequenceEqual(ReferenceTranslations.SupportedLocales));
    foreach (var locale in expectedLocales)
    {
        ReferenceTranslations.Translate("http-status-codes", locale, "Not Found");
        ReferenceTranslations.Translate("group-policy-reference", locale, "Minimum Password Length");
    }

    Equal("Non trouvé", ReferenceTranslations.Translate("http-status-codes", "fr", "Not Found"));
    Equal("Xác thực SPF không thành công", ReferenceTranslations.Translate("exchange-ndr-lookup", "vi", "SPF Validation Failed"));
    Equal("Failed Logon", ReferenceTranslations.Translate("windows-event-lookup", "en", "Failed Logon"));
    Equal("Not Found", ReferenceTranslations.Translate("http-status-codes", "unknown", "Not Found"));
    Equal("Ni najdeno", ReferenceTranslations.Translate("http-status-codes", "sl", "Not Found"));
    Equal("Najmanjša dolžina gesla", ReferenceTranslations.Translate("group-policy-reference", "SL", "Minimum Password Length"));
    Equal("Pridobi enega ali več uporabniških objektov Active Directory.", ReferenceTranslations.Translate("powershell-builder", "sl", "Gets one or more Active Directory user objects."));
    Equal("E-poštni naslov (EmailAddress)", ReferenceTranslations.Translate("powershell-builder", "sl", "EmailAddress"));
    Equal("Trenutni uporabnik (CurrentUser)", ReferenceTranslations.Translate("powershell-builder", "sl", "CurrentUser"));
    Equal("Opozorilo", ReferenceTranslations.Translate("group-policy-reference", "sl", "Warning"));
    Equal("Security", ReferenceTranslations.Translate("windows-event-lookup", "sl", "Security"));
    Equal("Hittades inte", ReferenceTranslations.Translate("http-status-codes", "sv", "Not Found"));
    Equal("Hämtar ett eller flera användarobjekt i Active Directory.", ReferenceTranslations.Translate("powershell-builder", "sv", "Gets one or more Active Directory user objects."));
    Equal("Varning", ReferenceTranslations.Translate("group-policy-reference", "sv", "Warning"));
    Equal("Niet gevonden", ReferenceTranslations.Translate("http-status-codes", "nl", "Not Found"));
    Equal("Firewalls en beveiligingsappliances", ReferenceTranslations.Translate("port-protocol-reference", "nl", "Firewall & Security Appliances"));
    Equal("ไม่พบ", ReferenceTranslations.Translate("http-status-codes", "th", "Not Found"));
    Equal("ความยาวรหัสผ่านขั้นต่ำ", ReferenceTranslations.Translate("group-policy-reference", "th", "Minimum Password Length"));
    Equal("غير موجود", ReferenceTranslations.Translate("http-status-codes", "ar", "Not Found"));
    Equal("Panjang Kata Sandi Minimum", ReferenceTranslations.Translate("group-policy-reference", "id", "Minimum Password Length"));
    Equal("Brandväggar och säkerhetsenheter", ReferenceTranslations.Translate("port-protocol-reference", "sv", "Firewall & Security Appliances"));
    Equal("E-postadress (EmailAddress)", ReferenceTranslations.Translate("powershell-builder", "sv", "EmailAddress"));
    Equal("찾을 수 없음", ReferenceTranslations.Translate("http-status-codes", "ko", "Not Found"));
    Equal("하나 이상의 Active Directory 사용자 개체를 가져옵니다.", ReferenceTranslations.Translate("powershell-builder", "ko", "Gets one or more Active Directory user objects."));
    Equal("경고", ReferenceTranslations.Translate("group-policy-reference", "ko", "Warning"));
    Equal("방화벽 및 보안 어플라이언스", ReferenceTranslations.Translate("port-protocol-reference", "ko", "Firewall & Security Appliances"));
    Equal("Security", ReferenceTranslations.Translate("windows-event-lookup", "ko", "Security"));
    Equal("Ruft ein oder mehrere Active Directory-Benutzerobjekte ab.", ReferenceTranslations.Translate("powershell-builder", "de", "Gets one or more Active Directory user objects."));
    Equal("Firewalls und Sicherheits-Appliances", ReferenceTranslations.Translate("port-protocol-reference", "de", "Firewall & Security Appliances"));
    Equal("1つ以上のActive Directoryユーザーオブジェクトを取得します。", ReferenceTranslations.Translate("powershell-builder", "ja", "Gets one or more Active Directory user objects."));
    Equal("ファイアウォールとセキュリティアプライアンス", ReferenceTranslations.Translate("port-protocol-reference", "ja", "Firewall & Security Appliances"));
}

static void CheckKillerCatalogs()
{
    Equal("KillerPivot", KillerCatalogs.ListModules("pivot").Single()["name"]);
    const string catalog = "{\"BETA.ps1\":{\"name\":\"Beta\",\"description\":\"Second\"},\"ALPHA.ps1\":{\"name\":\"Alpha\",\"description\":\"First\"}}";
    using var client = new HttpClient(new StaticHttpHandler(catalog));
    var scripts = KillerCatalogs.ListScriptsAsync("first", client).GetAwaiter().GetResult();
    Equal(1, scripts.Count);
    Equal("ALPHA.ps1", scripts[0].Filename);
    Equal("https://raw.githubusercontent.com/SteveTheKiller/killer-scripts/main/ALPHA.ps1", scripts[0].DownloadUrl);
}

static void CheckPowerShellBuilder()
{
    var results = PowerShellBuilder.Search("ActiveDirectory", 20);
    Equal(true, results.Count > 0);
    Equal("Get-ADUser", PowerShellBuilder.Get("get-aduser").GetProperty("cmdlet").GetString());
    var parameters = System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string, object> { ["Identity"] = "O'Brien", ["Properties"] = "DisplayName, mail" });
    var command = PowerShellBuilder.Build("Get-ADUser", parameters);
    Equal("Get-ADUser -Identity 'O''Brien' -Properties 'DisplayName','mail'", command.Command);
    Equal(false, command.RequiresAdmin);
    Throws<KeyNotFoundException>(() => PowerShellBuilder.Get("Not-A-Cmdlet"));

    // A parameter that takes text or a number says what it takes, and false is refused there like true, never dropped.
    foreach (var (cmdlet, name, value, says) in new (string, string, object, string)[]
    {
        ("Get-NetFirewallRule", "Enabled", true, "True, False, NotConfigured"), ("Get-NetFirewallRule", "Enabled", false, "True, False, NotConfigured"),
        ("Get-ADUser", "Identity", true, "jsmith"), ("Get-ADUser", "Filter", 5, "script block"),
    })
    {
        try { throw new InvalidOperationException($"{cmdlet} -{name} {value} was built as: {PowerShellBuilder.Build(cmdlet, System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string, object> { [name] = value })).Command}"); }
        catch (InvalidOperationException exception) { Equal((exception.Message, true), (exception.Message, exception.Message.StartsWith($"-{name} ", StringComparison.Ordinal) && exception.Message.Contains(says, StringComparison.Ordinal))); }
    }
    Equal("Get-NetFirewallRule -Enabled 'True'", PowerShellBuilder.Build("Get-NetFirewallRule", System.Text.Json.JsonSerializer.SerializeToElement(new { Enabled = "True" })).Command);

    // A parameter that takes $true or $false gets one, and a secure string or an object stays an expression, because a script block fails there.
    foreach (var (cmdlet, name, value, expected) in new (string, string, object, string)[]
    {
        ("New-ADUser", "Enabled", false, "New-ADUser -Enabled $false"), ("Set-SmbServerConfiguration", "EnableSMB1Protocol", "$false", "Set-SmbServerConfiguration -EnableSMB1Protocol $false"),
        ("Add-MailboxPermission", "AutoMapping", "True", "Add-MailboxPermission -AutoMapping $true"),
        ("New-ADUser", "AccountPassword", "(Read-Host -AsSecureString)", "New-ADUser -AccountPassword (Read-Host -AsSecureString)"), ("Set-Acl", "AclObject", "Get-Acl C:\\Source", "Set-Acl -AclObject (Get-Acl C:\\Source)"),
        ("Set-Acl", "AclObject", "$acl", "Set-Acl -AclObject $acl"), ("Update-MgUser", "UserId", "jsmith", "Update-MgUser -UserId 'jsmith'"), ("Get-MessageTraceV2", "ResultSize", "50", "Get-MessageTraceV2 -ResultSize 50"),
    })
        Equal(expected, PowerShellBuilder.Build(cmdlet, System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string, object> { [name] = value })).Command);
    Throws<InvalidOperationException>(() => PowerShellBuilder.Build("New-ADUser", System.Text.Json.JsonSerializer.SerializeToElement(new { Enabled = "maybe" })));
    Throws<InvalidOperationException>(() => PowerShellBuilder.Build("Get-NetFirewallRule", System.Text.Json.JsonSerializer.SerializeToElement(new { Profile = "Domain" })));
}

static void CheckPowerShellBuilderQuotes()
{
    foreach (var quote in new[] { "'", "‘", "’", "‚", "‛" })
    {
        var value = $"x{quote}; Write-Output INJECTED; {quote}";
        var parameters = System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string, object> { ["Identity"] = value, ["Properties"] = $"a{quote}b" });
        var command = PowerShellBuilder.Build("Get-ADUser", parameters);
        Equal($"Get-ADUser -Identity 'x{quote}{quote}; Write-Output INJECTED; {quote}{quote}' -Properties 'a{quote}{quote}b'", command.Command);
    }
}

static void CheckMicrosoftReferenceLookups()
{
    var counts = MicrosoftReferenceLookups.Counts;
    Equal(631, counts.Skus);
    foreach (var license in new[] { "SPE_E3_USGOV_GCCHIGH", "STANDARDWOFFPACK_IW_FACULTY", "Microsoft_365_F3_EEA_(no_Teams)", "DYN365_FINANCE" })
        Equal((license, true), (license, MicrosoftReferenceLookups.SearchSkus(license, 1).Any(entry => entry.StringId == license && entry.Description.Length > 0)));
    foreach (var license in new[] { "ENTRA_SUITE", "MCASFAS", "VIVA_INSIGHTS_P1", "RIGHTSMANAGEMENT_PREMIUM", "DESKLESSPACK_GOV" })
    {
        Equal((license, false), (license, MicrosoftReferenceLookups.SearchSkus(license, int.MaxValue).Any(entry => entry.StringId == license)));
    }

    Equal("7547a3fe-08ee-4ccb-b430-5077c5041653", MicrosoftReferenceLookups.SearchSkus("YAMMER_ENTERPRISE", 1)[0].Guid);
    Equal(262, counts.Errors);
    Equal(309, counts.Events);

    // The codes are the ones in the Windows SDK, and the signed number is always the same code.
    foreach (var (hex, name) in new[] { ("0x000003E6", "ERROR_NOACCESS"), ("0xC000005E", "STATUS_NO_LOGON_SERVERS"), ("0x80090322", "SEC_E_WRONG_PRINCIPAL"), ("0x80090324", "SEC_E_TIME_SKEW"), ("0x8007054B", "ERROR_NO_SUCH_DOMAIN"),
        ("0xC004F038", "SL_E_VL_NOT_ENOUGH_COUNT"), ("0x80310027", "FVE_E_FAILED_AUTHENTICATION"), ("0x0000232B", "DNS_ERROR_RCODE_NAME_ERROR"), ("0x80092013", "CRYPT_E_REVOCATION_OFFLINE"), ("0x80370102", "HCS_E_HYPERV_NOT_INSTALLED") })
        Equal((hex, name), (hex, MicrosoftReferenceLookups.SearchErrors(hex, 1).FirstOrDefault()?.Name));
    foreach (var entry in MicrosoftReferenceLookups.SearchErrors("", int.MaxValue))
        Equal((entry.Name, unchecked((int)Convert.ToUInt32(entry.Hex, 16))), (entry.Name, entry.Decimal));

    // The numbers are the ones Windows writes to its own logs.
    foreach (var (id, name) in new[] { (310, "Task Engine Started"), (325, "Task Queued"), (300, "Printer Created"), (11005, "Wireless Security Succeeded"), (24582, "Volume Decryption Complete"), (10003, "LAPS Policy Processing Started"),
        (8022, "AppLocker: Blocked Packaged App"), (6421, "Device Enabled"), (1007, "Group Policy: Site Not Found") })
        Equal((id, name, true), (id, name, MicrosoftReferenceLookups.SearchEvents(name, 20).Any(entry => entry.Id == id && entry.Name == name)));
    Equal(159, counts.Ndrs);
    Equal("ERROR_ACCESS_DENIED", MicrosoftReferenceLookups.SearchErrors("0x00000005", 1)[0].Name);
    Equal(4625, MicrosoftReferenceLookups.SearchEvents("failed logon", 1)[0].Id);
    Equal("5.7.23", MicrosoftReferenceLookups.SearchNdrs("SPF Validation Failed", 1)[0].Code);
    Equal("CBS_E_SOURCE_MISSING", MicrosoftReferenceLookups.SearchErrors("0x800F081F", 1)[0].Name);
    Equal(true, MicrosoftReferenceLookups.SearchEvents("Schannel", 20).Any(entry => entry.Id == 36887));
    Equal(true, MicrosoftReferenceLookups.SearchNdrs("5.7.705", 5).Any(entry => entry.Code == "5.7.705"));

    // The exact number or code stands first, then the ones that begin with it, then every other match.
    CheckOrder("41", MicrosoftReferenceLookups.SearchEvents("41", 20), entry => [$"{entry.Id}"]);
    CheckOrder("4624", MicrosoftReferenceLookups.SearchEvents("4624", 20), entry => [$"{entry.Id}"]);
    CheckOrder("5", MicrosoftReferenceLookups.SearchErrors("5", 20), entry => [$"{entry.Decimal}", entry.Hex, entry.Name]);
    CheckOrder("0x80070005", MicrosoftReferenceLookups.SearchErrors("0x80070005", 20), entry => [$"{entry.Decimal}", entry.Hex, entry.Name]);
    CheckOrder("5.7.1", MicrosoftReferenceLookups.SearchNdrs("5.7.1", 20), entry => [entry.Code]);
    CheckOrder("SPE_E5", MicrosoftReferenceLookups.SearchSkus("spe_e5", 20), entry => [entry.Guid, entry.StringId]);
    CheckOrder("80", PortProtocolLookup.Search("80", 20), entry => [entry.Port.ToString()]);
    CheckOrder("53", PortProtocolLookup.Search("53", 20), entry => [entry.Port.ToString()]);
}

static void CheckOrder<T>(string query, IReadOnlyList<T> found, Func<T, string[]> codes)
{
    var ranks = found.Select(entry => codes(entry).Any(code => code.Equals(query, StringComparison.OrdinalIgnoreCase)) ? 0
        : codes(entry).Any(code => code.StartsWith(query, StringComparison.OrdinalIgnoreCase)) ? 1 : 2).ToArray();
    Equal((query, 0), (query, ranks[0]));
    Equal((query, true), (query, ranks.SequenceEqual(ranks.Order())));
}

static void CheckPortProtocolLookup()
{
    Equal(480, PortProtocolLookup.Count);
    Equal(true, PortProtocolLookup.Search("Fortinet", 100).Any(entry => entry.Port.ValueKind == System.Text.Json.JsonValueKind.Number && entry.Port.GetInt32() == 541 && entry.Protocol == "TCP"));
    foreach (var (vendor, port) in new[] { ("Fortinet", 8013), ("SonicWall", 4433), ("UniFi", 8080), ("Palo Alto", 3978), ("Sophos", 4444), ("Check Point", 18190), ("Cisco", 8305), ("WatchGuard", 8080), ("MikroTik", 8291) })
        Equal(true, PortProtocolLookup.Search(vendor, 100).Any(entry => entry.Port.ValueKind == System.Text.Json.JsonValueKind.Number && entry.Port.GetInt32() == port));
    Equal(true, PortProtocolLookup.Search("Calyptix", 100).Any(entry => entry.Port.ValueKind == System.Text.Json.JsonValueKind.String && entry.Port.GetString() == "Configured"));
    var result = PortProtocolLookup.Search("HTTPS", 10);
    Equal("HTTP", result[0].Service);
    Equal(80, result[0].Port.GetInt32());
}

static void CheckHttpStatusLookup()
{
    Equal(91, HttpStatusLookup.Count);
    var result = HttpStatusLookup.Search("not found", 10);
    Equal(404, result[0].Code);
    Equal("Not Found", result[0].Name);
    foreach (var (name, code) in new[] { ("Content Too Large", 413), ("Payload Too Large", 413), ("Unprocessable Content", 422), ("Unprocessable Entity", 422) })
        Equal((name, code), (name, HttpStatusLookup.Search(name, 1).FirstOrDefault()?.Code ?? 0));
}

static void CheckSafeRegex()
{
    var result = SafeRegex.Test("(cat)|(dog)", "Cat dog cat", true, true, false, true);
    Equal(3, result.Matches.Count);
    Equal("Cat", result.Matches[0].Match);
    Equal(null, result.Matches[0].Groups[1]);
}

static void CheckEmailHeaders()
{
    var parsed = EmailHeaderParser.Parse("From: Sender <sender@example.com>\r\nSender: relay@other.example\r\nAuthentication-Results: mx.example; spf=pass smtp.mailfrom=example.com; dkim=fail header.d=example.com\r\nX-MS-Exchange-Organization-SCL: 5");
    Equal(true, parsed.SenderMismatch);
    Equal("Spam", parsed.SclLabel);
    Equal(2, parsed.Auth.Count);
}

static void CheckEmailRecords()
{
    Equal("v=spf1 include:_spf.google.com ip4:192.0.2.0/24 ip6:2001:db8::/32 -all", EmailRecords.BuildSpf(["include:_spf.google.com"], ["192.0.2.0/24", "2001:db8::/32"], "-all"));
    Equal("v=DMARC1; p=quarantine; sp=reject; pct=50; rua=mailto:reports@example.com; adkim=s", EmailRecords.BuildDmarc("quarantine", "reject", 50, ["reports@example.com"], [], "s", ""));
}

static void CheckUrlAndCsv()
{
    using var document = System.Text.Json.JsonDocument.Parse("[{\"a\":1,\"b\":\"hello, world\"},{\"a\":2,\"c\":null}]");
    Equal("a,b,c\n1,\"hello, world\",\n2,,null", JsonCsv.Convert(document.RootElement));
    using var hostile = System.Text.Json.JsonDocument.Parse("[{\"=cmd\":\"=HYPERLINK(\\\"x\\\")\",\"a,b\":\"say \\\"hi\\\"\",\"n\":-5,\"t\":\"line1\\nline2\",\"p\":\"+1\",\"m\":\"-x\",\"at\":\"@SUM(A1)\",\"tab\":\"\\tx\"}]");
    Equal("'=cmd,\"a,b\",n,t,p,m,at,tab\n\"'=HYPERLINK(\"\"x\"\")\",\"say \"\"hi\"\"\",-5,\"line1\nline2\",'+1,'-x,'@SUM(A1),'\tx", JsonCsv.Convert(hostile.RootElement));
    var url = UrlParser.Parse("https://user:pass@example.com:8443/a%20b?x=1&x=two+words#top");
    Equal("https:", url.Protocol);
    Equal("example.com", url.Hostname);
    Equal("8443", url.Port);
    Equal("two words", url.SearchParams[1][1]);
}

static void CheckStructuredJson()
{
    Equal("{\n   \"a\": 1,\n   \"b\": 2\n}", StructuredJson.Format("{b:2,a:1,}"));
    Equal("{\"text\":\"it's valid\",\"hex\":16}", StructuredJson.Minify("{/*comment*/text:'it\\'s valid',hex:0x10}"));
    var difference = System.Text.Json.JsonSerializer.SerializeToElement(StructuredJson.Diff("{ a: 1, same: true }", "{ a: 2, same: true }"));
    Equal("children-updated", difference.GetProperty("status").GetString());
    Equal(1, difference.GetProperty("children").GetArrayLength());
    Equal("updated", difference.GetProperty("children")[0].GetProperty("status").GetString());
    Throws<FormatException>(() => StructuredJson.Parse("{ broken:"));
}

static void CheckXmlJson()
{
    Equal("<a>\n  <b>text</b>\n</a>", XmlFormatter.Format("<a><b>text</b></a>"));
    Equal("<a>\n  <b>\n    text\n  </b>\n</a>", XmlFormatter.Format("<a><b>text</b></a>", 2, false));
    Equal("{\n  \"a\": {\n    \"_attributes\": {\n      \"x\": \"1\"\n    }\n  }\n}", XmlJsonConverter.XmlToJson("<a x=\"1\"/>"));
    Equal("<root>\n  <item id=\"1\">one</item>\n  <item>two</item>\n</root>", XmlJsonConverter.JsonToXml("{root:{item:[{_attributes:{id:'1'},_text:'one'},{_text:'two'}]}}"));
    Throws<System.Xml.XmlException>(() => XmlJsonConverter.XmlToJson("<root><"));
}

static void CheckYamlToml()
{
    Equal("{\n  \"a\": 1\n}", StructuredTextConverter.YamlToJson("a: 1"));
    Equal("{\n  \"a\": 1\n}", StructuredTextConverter.TomlToJson("a = 1"));
    Equal("a: 1\n", StructuredTextConverter.JsonToYaml("{a:1}"));
    Equal("a = 1", StructuredTextConverter.JsonToToml("{a:1}"));
    Equal("a: 1\nb: 2\n", StructuredTextConverter.FormatYaml("b: 2\na: 1", 2, true));

    // YAML 1.1 readers take these words for true, false or null, so text that says them is quoted.
    foreach (var word in new[] { "y", "Y", "n", "N", "yes", "Yes", "yEs", "no", "NO", "on", "On", "off", "OFF", "true", "tRue", "false", "fAlse", "null", "nUll", "~", "" })
    {
        Equal($"a: \"{word}\"\n", StructuredTextConverter.JsonToYaml($"{{\"a\":\"{word}\"}}"));
        Equal($"a: \"{word}\"\n", StructuredTextConverter.TomlToYaml($"a = \"{word}\""));
        Equal($"\"{word}\": 1\n", StructuredTextConverter.JsonToYaml($"{{\"{word}\":1}}"));
        Equal($"{{\n  \"a\": \"{word}\"\n}}", StructuredTextConverter.YamlToJson(StructuredTextConverter.JsonToYaml($"{{\"a\":\"{word}\"}}")));
    }
    Equal("a: true\nb: false\nc: nobody\nd: yes sir\n", StructuredTextConverter.JsonToYaml("{\"a\":true,\"b\":false,\"c\":\"nobody\",\"d\":\"yes sir\"}"));
    // Formatting keeps what the file said: a bare yes may mean true to its reader, and a quoted one is text.
    Equal("\"off\": \"no\"\non:\n  push: yes\n  tags:\n    - \"y\"\n    - n\n",
        StructuredTextConverter.FormatYaml("on:\n  push: yes\n  tags: ['y', n]\n'off': \"no\"", 2, true));
    Equal("a: \"yes\"\nb: yes\n", StructuredTextConverter.FormatYaml("a: !!str yes\nb: yes"));

    // The same readers count 12:30:45 in sixties and get 45045, so text that looks like a clock is quoted too.
    foreach (var clock in new[] { "12:30:45", "12:30", "1:2:3", "07:32:00", "07:32:00.5", "-12:30", "+1:00", "22:22", "100:59", "00:11:22:33:44:55" })
    {
        Equal($"a: \"{clock}\"\n", StructuredTextConverter.JsonToYaml($"{{\"a\":\"{clock}\"}}"));
        Equal($"a: \"{clock}\"\n", StructuredTextConverter.TomlToYaml($"a = \"{clock}\""));
        Equal($"\"{clock}\":\n  - \"{clock}\"\n", StructuredTextConverter.JsonToYaml($"{{\"{clock}\":[\"{clock}\"]}}"));
        Equal($"a: {clock}\nb: \"{clock}\"\n", StructuredTextConverter.FormatYaml($"a: {clock}\nb: '{clock}'"));
        Equal($"{{\n  \"a\": \"{clock}\"\n}}", StructuredTextConverter.YamlToJson($"a: \"{clock}\""));
    }
    // These aren't read as numbers anywhere, so they stay plain.
    foreach (var plain in new[] { "12:60", "8080:80", "12:30:45 PM", "at 12:30", "aa:bb:cc", "1.5:30", "2026-03-01T12:30:45Z", "2001:db8::1" })
        Equal($"a: {plain}\n",StructuredTextConverter.JsonToYaml($"{{\"a\":\"{plain}\"}}"));
}

static void CheckTomlDates()
{
    foreach (var (written, expected) in new[]
    {
        ("1979-05-27T07:32:00Z", "1979-05-27T07:32:00Z"),
        ("1979-05-27 07:32:00.120Z", "1979-05-27T07:32:00.120Z"),
        ("1979-05-27T00:32:00-07:00", "1979-05-27T00:32:00-07:00"),
        ("1979-05-27T00:32:00.999999+05:30", "1979-05-27T00:32:00.999999+05:30"),
        ("1979-05-27T07:32:00", "1979-05-27T07:32:00"),
        ("1979-05-27T00:32:00.5", "1979-05-27T00:32:00.5"),
        ("1979-05-27", "1979-05-27"),
        ("0001-01-01", "0001-01-01"),
        ("07:32:00", "07:32:00"),
        ("00:32:00.999999", "00:32:00.999999"),
    })
    {
        Equal($"{{\n  \"d\": \"{expected}\"\n}}", StructuredTextConverter.TomlToJson($"d = {written}"));
        // YAML has no time without a date, so a time is quoted like any other text that looks like a clock.
        Equal(expected.Contains('-') ? $"d: {expected}\n" : $"d: \"{expected}\"\n", StructuredTextConverter.TomlToYaml($"d = {written}"));
    }

    const string nested = """
        days = [1979-05-27, [07:32:00]]
        span = { start = 1979-05-27T07:32:00, zone = { at = 1979-05-27T00:32:00-07:00 } }
        [table]
        day = 1979-05-27
        [[entries]]
        at = 07:32:00.5
        """;
    Equal("{\"days\":[\"1979-05-27\",[\"07:32:00\"]],\"span\":{\"start\":\"1979-05-27T07:32:00\",\"zone\":{\"at\":\"1979-05-27T00:32:00-07:00\"}},\"table\":{\"day\":\"1979-05-27\"},\"entries\":[{\"at\":\"07:32:00.5\"}]}",
        System.Text.Json.Nodes.JsonNode.Parse(StructuredTextConverter.TomlToJson(nested))!.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    Equal("days:\n  - 1979-05-27\n  - - \"07:32:00\"\nspan:\n  start: 1979-05-27T07:32:00\n  zone:\n    at: 1979-05-27T00:32:00-07:00\ntable:\n  day: 1979-05-27\nentries:\n  - at: \"07:32:00.5\"\n",
        StructuredTextConverter.TomlToYaml(nested));
}

static void CheckYamlLineEndings()
{
    // Each value goes under a key, in a list, in a nested table and in a key, through every converter that writes YAML.
    foreach (var value in new[] { "x\r\ny", "x\r\ny\nz", "x\ny\r\n", "x\r\n", "\r\nx", "\r\n", "x\r\n\r\n", "x\ry", "x\ny", "x\n", "1\r\n" })
    {
        var quoted = System.Text.Json.JsonSerializer.Serialize(value);
        var key = System.Text.Json.JsonSerializer.Serialize("key " + value);
        var json = $"{{\"a\":{quoted},\"list\":[{quoted}],{key}:{{\"b\":{quoted}}}}}";
        var toml = $"a = {quoted}\nlist = [{quoted}]\n[{key}]\nb = {quoted}\n";
        foreach (var yaml in new[]
        {
            StructuredTextConverter.JsonToYaml(json),
            StructuredTextConverter.TomlToYaml(toml),
            StructuredTextConverter.FormatYaml(json),
            StructuredTextConverter.FormatYaml(json, 4, true),
        })
        {
            var read = System.Text.Json.Nodes.JsonNode.Parse(StructuredTextConverter.YamlToJson(yaml))!;
            Equal(value, read["a"]!.GetValue<string>());
            Equal(value, read["list"]![0]!.GetValue<string>());
            Equal(true, read["key " + value] is not null);
            Equal(value, read["key " + value]!["b"]!.GetValue<string>());
        }
    }

    Equal("a: \"x\\r\\ny\\nz\"\n", StructuredTextConverter.JsonToYaml("{\"a\":\"x\\r\\ny\\nz\"}"));
    // Text with plain line endings stays a readable block.
    Equal("a: >\n  x\n\n  y\n", StructuredTextConverter.JsonToYaml("{\"a\":\"x\\ny\\n\"}"));
    Equal("a: >\n  x\n\n  y\n", StructuredTextConverter.TomlToYaml("a = \"x\\ny\\n\""));
    Equal("a: >\n  x\n\n  y\n", StructuredTextConverter.FormatYaml("a: \"x\\ny\\n\""));
}

static void CheckYamlUnusualText()
{
    // Less common line breaks, and keys with an asterisk after a space, read back as they were written.
    foreach (var text in new[] { "a\u0085b", "a\u0085", "\u0085\na", "ab\u2028z", "a\n\u2028b", "a\u2029b", "a *b", "Name *", "a\t*", "a *b*c" })
    {
        var quoted = System.Text.Json.JsonSerializer.Serialize(text);
        var json = $"{{{quoted}:{quoted},\"list\":[{{{quoted}:{{{quoted}:1}}}}]}}";
        foreach (var yaml in new[] { StructuredTextConverter.JsonToYaml(json), StructuredTextConverter.FormatYaml(json, 9, true) })
        {
            var read = System.Text.Json.Nodes.JsonNode.Parse(StructuredTextConverter.YamlToJson(yaml))!;
            Equal(text, read[text]!.GetValue<string>());
            Equal(true, read["list"]![0]![text]![text] is not null);
        }
    }

    // These are escaped, because YAML readers disagree on whether they end a line.
    Equal("a: \"x\\Ly\\Pz\\N\"\n", StructuredTextConverter.JsonToYaml("{\"a\":\"x\\u2028y\\u2029z\\u0085\"}"));
    // Only a first key needs the quotes. Everything else keeps its plain form.
    Equal("\"a *b\": x *y\nc *d: 1\n", StructuredTextConverter.JsonToYaml("{\"a *b\":\"x *y\",\"c *d\":1}"));

    // Calls on different threads do not affect each other's quoting.
    Parallel.For(0, 2000, index => Equal(
        index % 2 == 0 ? "\"a *b\": x *y\nc *d: 1\n" : "- x *y\n- x *y\n",
        StructuredTextConverter.JsonToYaml(index % 2 == 0 ? "{\"a *b\":\"x *y\",\"c *d\":1}" : "[\"x *y\",\"x *y\"]")));

    foreach (var size in new[] { 1, 10 }) Throws<ArgumentOutOfRangeException>(() => StructuredTextConverter.FormatYaml("a: 1", size));
    Equal("a:\n         b: 1\n", StructuredTextConverter.FormatYaml("a:\n  b: 1", 9));
}

static void CheckMetaTags()
{
    var html = MetaTags.Generate("website", [new("title", "KillerTools"), new("url", "https://killertools.net")]);
    Equal(true, html.Contains("<meta property=\"og:title\" content=\"KillerTools\" />", StringComparison.Ordinal));
    Equal(true, html.Contains("<meta name=\"twitter:title\" content=\"KillerTools\" />", StringComparison.Ordinal));
    Equal(true, MetaTags.Generate("website", [new("title", "A \"B\" & C")]).Contains("A &quot;B&quot; &amp; C", StringComparison.Ordinal));
    Throws<ArgumentException>(() => MetaTags.Generate("website", [new("unknown", "value")]));

    // Article, book, profile, music and video fields are properties of their own in Open Graph, not og: ones.
    foreach (var (type, field) in new[] { ("article", "article:author"), ("book", "book:isbn"), ("profile", "profile:first_name"), ("music.song", "music:album:track"), ("video.movie", "video:actor") })
    {
        var typed = MetaTags.Generate(type, [new(field, "x"), new("image:alt", "y")]);
        Equal(true, typed.Contains($"<meta property=\"{field}\" content=\"x\" />", StringComparison.Ordinal));
        Equal(true, typed.Contains($"<meta property=\"og:type\" content=\"{type}\" />", StringComparison.Ordinal));
        Equal(true, typed.Contains("<meta property=\"og:image:alt\" content=\"y\" />", StringComparison.Ordinal));
    }
}

static void CheckCronDescriptions()
{
    Equal("Every 5 minutes, every hour, every day", CronDescriptions.Describe("*/5 * * * *"));
    Throws<FormatException>(() => CronDescriptions.Describe("not a cron expression"));

    // Every number has to be one its field can hold, on its own, in a list, in a range or as a step.
    foreach (var (expression, field) in new[]
    {
        ("99 99 * * *", "minute"), ("60 * * * *", "minute"), ("0 24 * * *", "hour"), ("0 0 0 * *", "day of the month"), ("0 0 32 * *", "day of the month"),
        ("0 0 * 0 *", "month"), ("0 0 * 13 *", "month"), ("0 0 * * 8", "day of the week"), ("5,60 * * * *", "minute"), ("0 8-25 * * *", "hour"),
        ("*/0 * * * *", "minute"), ("*/90 * * * *", "minute"), ("0 1/99 * * *", "hour"), ("0 0 1,,2 * *", "day of the month"), ("0 0 * JAM *", "month"),
        ("60 0 0 * * *", "second"), ("0 0 0 1 1 * 1800", "year"), ("0 0 * * MON#6", "day of the week"), ("0 0 40W * *", "day of the month"), ("-1 * * * *", "minute"),
    })
    {
        try { throw new InvalidOperationException($"{expression} was described as: {CronDescriptions.Describe(expression)}"); }
        catch (FormatException exception) { Equal((expression, true), (expression, exception.Message.Contains(field, StringComparison.Ordinal))); }
    }
    Throws<FormatException>(() => CronDescriptions.Describe("0 0 * * 0", dayOfWeekStartIndexZero: false));

    // What a field can hold still works, at both ends and in every form.
    foreach (var expression in new[]
    {
        "0 0 1 1 0", "59 23 31 12 7", "0,15,59 * * * *", "0 0-23/2 * * *", "*/59 * * * *", "0 9 * JAN-DEC MON-FRI", "0 9 * jan sun", "0 0 L * *", "0 0 LW * *", "0 0 15W * *", "0 0 L-3 * ?",
        "0 0 ? * MON#2", "0 0 ? * 5L", "30 0 9 * * 1-5", "0 0 18 ? * SUN", "0 0 12 1 1 ? 2027", "0 0 12 * * ? 2026-2030",
    })
        Equal((expression, true), (expression, CronDescriptions.Describe(expression).Length > 0));
    Equal(true, CronDescriptions.Describe("0 0 * * 7", dayOfWeekStartIndexZero: false).Contains("Saturday", StringComparison.Ordinal));

    // The names cron gives the usual schedules.
    foreach (var (name, expression) in new[]
    {
        ("@hourly", "0 * * * *"), ("@daily", "0 0 * * *"), ("@midnight", "0 0 * * *"), ("@weekly", "0 0 * * SUN"), ("@monthly", "0 0 1 * *"), ("@yearly", "0 0 1 1 *"), ("@annually", "0 0 1 1 *"), (" @Daily ", "0 0 * * *"),
    })
        Equal(CronDescriptions.Describe(expression), CronDescriptions.Describe(name));
    Equal(true, CronDescriptions.Describe("@weekly", dayOfWeekStartIndexZero: false).Contains("Sunday", StringComparison.Ordinal));
    Throws<FormatException>(() => CronDescriptions.Describe("@reboot"));
}

static void CheckNetworkCalculations()
{
    var range = Ipv4Tools.CoverRange("192.168.1.1", "192.168.7.255");
    Equal("192.168.0.0/21", range.NewCidr);
    Equal(1791L, range.OldSize);

    var subnet = Ipv4Tools.CalculateSubnet("192.168.1.25/24");
    Equal("192.168.1.0/24", subnet.Cidr);
    Equal("192.168.1.255", subnet.BroadcastAddress);
    Equal(254L, subnet.UsableHosts);
    Equal(2L, Ipv4Tools.CalculateSubnet("192.0.2.0/31").UsableHosts);
    Equal(1L, Ipv4Tools.CalculateSubnet("192.0.2.0/32").UsableHosts);

    Equal("fd5b:9179:b4b9::/48", Ipv6Ula.Generate("00:11:22:33:44:55", 1700000000000).Ula48);
}

static void CheckDnsLookup()
{
    const string response = "{\"Status\":0,\"Answer\":[{\"name\":\"example.com.\",\"type\":1,\"TTL\":300,\"data\":\"192.0.2.1\"}]}";
    using var client = new HttpClient(new StaticHttpHandler(response));
    var result = DomainDnsLookup.LookupAsync("EXAMPLE.COM", "A", client).GetAwaiter().GetResult();
    Equal(0, result.Status);
    Equal(new DnsAnswer("example.com.", 1, 300, "192.0.2.1"), result.Answers.Single());
    Throws<FormatException>(() => DomainDnsLookup.LookupAsync("not a domain", "A", client).GetAwaiter().GetResult());
    Equal(1, DomainDnsLookup.LookupAsync("example.xn--p1ai", "A", client).GetAwaiter().GetResult().Answers.Count);
}

static void CheckIpAddressLookup()
{
    const string bootstrap4 = """{"services":[[["8.0.0.0/8","193.0.0.0/8"],["http://rdap.arin.net/registry/","https://rdap.arin.net/registry/"]],[["1.0.0.0/8"],["https://rdap.apnic.net/"]],[["193.0.0.0/16"],["https://rdap.db.ripe.net/"]],[["177.0.0.0/8"],["https://rdap.lacnic.net/rdap/"]]]}""";
    const string bootstrap6 = """{"services":[[["2001:4800::/23"],["https://rdap.arin.net/registry/"]]]}""";
    const string google = """
        {"name":"GOGL","startAddress":"8.8.8.0","endAddress":"8.8.8.255","cidr0_cidrs":[{"v4prefix":"8.8.8.0","length":24}],"events":[{"eventAction":"last changed","eventDate":"2023-12-28T17:24:56-05:00"},{"eventAction":"registration","eventDate":"2023-12-28T17:24:56-05:00"}],
        "entities":[{"roles":["registrant"],"vcardArray":["vcard",[["version",{},"text","4.0"],["fn",{},"text","Google LLC"],["adr",{"label":"1600 Amphitheatre Parkway\nMountain View\nCA\n94043\nUnited States"},"text",["","","","","","",""]],["kind",{},"text","org"]]],
        "entities":[{"roles":["abuse"],"vcardArray":["vcard",[["fn",{},"text","Abuse"],["kind",{},"text","group"],["email",{},"text","network-abuse@google.com"]]]}]}]}
        """;
    // RIPE lists the account that maintains the record as a registrant and an individual, and its text has the owner.
    const string cable = """
        {"name":"CUSTOMERS-12","country":"DE","startAddress":"193.0.0.0","endAddress":"193.0.7.255","remarks":[{"title":"Truncated","type":"object truncated due to server policy","description":["Some of the data in this object has been removed."]},{"description":["Example Broadband Customer 12"]}],
        "entities":[{"roles":["registrant"],"vcardArray":["vcard",[["fn",{},"text","MNT-EXAMPLE"],["kind",{},"text","individual"]]]}]}
        """;

    static IpAddressOwner Look(string address, Dictionary<string, (int Status, string Text)> answers, List<string>? asked = null)
    {
        using var client = new HttpClient(new ScriptedHandler(answers, asked ?? []));
        return IpAddressLookup.LookupAsync(address, client).GetAwaiter().GetResult();
    }
    Dictionary<string, (int Status, string Text)> Servers(params (string Address, int Status, string Text)[] more) => more
        .Append(("https://data.iana.org/rdap/ipv4.json", 200, bootstrap4)).Append(("https://data.iana.org/rdap/ipv6.json", 200, bootstrap6))
        .ToDictionary(item => item.Item1, item => (item.Item2, item.Item3));

    var owner = Look(" 8.8.8.8 ", Servers(("https://rdap.arin.net/registry/ip/8.8.8.8", 200, google)));
    Equal(new IpAddressOwner("8.8.8.8", null, "Google LLC", "GOGL", "8.8.8.0/24", "United States", "ARIN", "2023-12-28", "2023-12-28", "network-abuse@google.com"), owner);

    // The longest matching block names the registry, and without block sizes the range is written out.
    owner = Look("193.0.6.139", Servers(("https://rdap.db.ripe.net/ip/193.0.6.139", 200, cable)));
    Equal(new IpAddressOwner("193.0.6.139", null, "Example Broadband Customer 12", "CUSTOMERS-12", "193.0.0.0 - 193.0.7.255", "DE", "RIPE NCC", null, null, null), owner);

    // LACNIC writes the block size as text. An IPv6 address is asked for in its short form.
    Equal("177.10.8.0/21", Look("177.10.10.10", Servers(("https://rdap.lacnic.net/rdap/ip/177.10.10.10", 200, """{"cidr0_cidrs":[{"length":"21","v4prefix":"177.10.8.0"}]}"""))).Range);
    Equal("ARIN", Look("2001:4860:4860:0:0:0:0:8888", Servers(("https://rdap.arin.net/registry/ip/2001:4860:4860::8888", 200, "{}"))).Registry);

    // A registry sends on addresses that moved, but only to another registry.
    Equal("APNIC", Look("8.1.1.1", Servers(("https://rdap.arin.net/registry/ip/8.1.1.1", 302, "https://rdap.apnic.net/ip/8.1.1.1"), ("https://rdap.apnic.net/ip/8.1.1.1", 200, "{}"))).Registry);
    Equal("NIC.br", Look("177.1.1.1", Servers(("https://rdap.lacnic.net/rdap/ip/177.1.1.1", 302, "https://rdap.registro.br/ip/177.1.1.1"), ("https://rdap.registro.br/ip/177.1.1.1", 200, "{}"))).Registry);
    Equal("KRNIC", Look("1.1.1.1", Servers(("https://rdap.apnic.net/ip/1.1.1.1", 302, "https://krnic.rdap.apnic.net/ip/1.1.1.1"), ("https://krnic.rdap.apnic.net/ip/1.1.1.1", 200, "{}"))).Registry);
    foreach (var target in new[] { "https://example.net/ip/8.1.1.1", "https://evilrdap.apnic.net/ip/8.1.1.1","http://rdap.apnic.net/ip/8.1.1.1", "https://rdap.arin.net/registry/ip/8.1.1.1" })
        Throws<HttpRequestException>(() => Look("8.1.1.1", Servers(("https://rdap.arin.net/registry/ip/8.1.1.1", 302, target))));
    Throws<KeyNotFoundException>(() => Look("8.1.1.1", Servers(("https://rdap.arin.net/registry/ip/8.1.1.1", 404, ""))));
    Throws<InvalidOperationException>(() => Look("9.9.9.9", Servers()));

    // Addresses without an owner are explained without asking anyone.
    foreach (var (address, kind) in new[]
    {
        ("10.1.2.3", "private"), ("172.31.255.255", "private"), ("192.168.1.1", "private"), ("fd12::1", "private"), ("100.64.0.1", "shared"), ("127.0.0.1", "loopback"), ("::1", "loopback"),
        ("169.254.1.1", "link-local"), ("fe80::1", "link-local"), ("192.0.2.1", "documentation"), ("203.0.113.9", "documentation"), ("2001:db8::1", "documentation"), ("198.19.0.1", "testing"),
        ("224.0.0.251", "multicast"), ("ff02::1", "multicast"), ("0.0.0.0", "reserved"), ("255.255.255.255", "reserved"), ("::", "reserved"), ("4000::1", "reserved"), ("::ffff:192.168.1.1", "private"),
    })
    {
        var asked = new List<string>();
        Equal((address, kind, 0), (address, Look(address, [], asked).Special, asked.Count));
    }
    foreach (var bad in new[] { "", "1", "127.1", "0x7f.0.0.1", "010.0.0.1", "256.1.1.1", "1.2.3.4.5", "fe80::1%eth0", "[::1]", "example.com", "8.8.8.8/24", "::g" })
        Throws<FormatException>(() => Look(bad, []));

    static OwnIpAddress Own(string text)
    {
        using var client = new HttpClient(new ScriptedHandler(new() { ["https://killertools.net/api/my-ip"] = (200, text) }, []));
        return IpAddressLookup.OwnAsync(client).GetAwaiter().GetResult();
    }
    Equal(new OwnIpAddress("203.0.113.7", 64500, "Example Net", "Chicago", "Illinois", "US"), Own("""{"address":"203.0.113.7","asn":64500,"provider":"Example Net","city":"Chicago","region":"Illinois","country":"US"}"""));
    Equal(new OwnIpAddress("2001:db8::7", null, null, null, null, null), Own("""{"address":"2001:db8::7","asn":null,"provider":null,"city":null,"region":null,"country":null}"""));
    Throws<InvalidDataException>(() => Own("""{"error":"no"}"""));
}

static void CheckDnsPropagation()
{
    static string Json(int status, params (int Type, int Ttl, string Data)[] answers) => System.Text.Json.JsonSerializer.Serialize(new { Status = status, Answer = answers.Select(answer => new { name = "example.com.", type = answer.Type, TTL = answer.Ttl, data = answer.Data }) });
    static DnsPropagationResult Ask(string type, string? cloudflare, string? google)
    {
        using var client = new HttpClient(new PerHostHandler(new() { ["cloudflare-dns.com"] = cloudflare, ["dns.google"] = google }));
        return DomainDnsLookup.CompareResolversAsync("Example.com", type, client).GetAwaiter().GetResult();
    }

    // The order and the remaining cache time differ between resolvers that hold the same records.
    var same = Ask("A", Json(0, (1, 300, "192.0.2.1"), (1, 300, "192.0.2.2")), Json(0, (1, 20, "192.0.2.2"), (1, 25, "192.0.2.1")));
    Equal(("example.com", "A", (bool?)true), (same.Name, same.Type, same.Agree));
    Equal("Cloudflare 300 False, Google 20 False", string.Join(", ", same.Resolvers.Select(resolver => $"{resolver.Name} {resolver.Ttl} {resolver.Filters}")));

    // An alias on the way is shown but not compared, and names, addresses and texts are compared as what they mean.
    Equal((bool?)true, Ask("A", Json(0, (5, 60, "a.example.net."), (1, 60, "192.0.2.1")), Json(0, (1, 60, "192.0.2.1"))).Agree);
    Equal((bool?)true, Ask("MX", Json(0, (15, 60, "10 Mail.example.com.")), Json(0, (15, 60, "10 mail.example.com"))).Agree);
    Equal((bool?)true, Ask("AAAA", Json(0, (28, 60, "2001:db8:0:0:0:0:0:1")), Json(0, (28, 60, "2001:DB8::1"))).Agree);
    Equal((bool?)true, Ask("TXT", Json(0, (16, 60, "\"v=spf1 \" \"-all\"")), Json(0, (16, 60, "v=spf1 -all"))).Agree);
    Equal((bool?)false, Ask("TXT", Json(0, (16, 60, "\"Key=A\"")), Json(0, (16, 60, "key=a"))).Agree);

    Equal((bool?)false, Ask("A", Json(0, (1, 60, "192.0.2.1")), Json(0, (1, 60, "192.0.2.9"))).Agree);
    Equal((bool?)false, Ask("A", Json(3), Json(0, (1, 60, "192.0.2.9"))).Agree);
    Equal((bool?)true, Ask("A", Json(3), Json(3)).Agree);

    // A resolver that can't be reached never costs the other's answer, and one answer alone agrees with nobody.
    foreach (var broken in new[] { null, "not json" })
    {
        var alone = Ask("A", Json(0, (1, 60, "192.0.2.1")), broken);
        Equal((bool?)null, alone.Agree);
        Equal("True, False", string.Join(", ", alone.Resolvers.Select(resolver => resolver.Answered)));
    }
    Equal((bool?)null, Ask("A", null, null).Agree);
    Throws<FormatException>(() => DomainDnsLookup.CompareResolversAsync("not a domain").GetAwaiter().GetResult());
    Throws<ArgumentException>(() => DomainDnsLookup.CompareResolversAsync("example.com", "ANY").GetAwaiter().GetResult());
}

static void CheckRdapLookup()
{
    const string bootstrap = "{\"services\":[[[\"com\",\"xn--p1ai\"],[\"https://rdap.example.net/\"]]]}";
    const string response = "{\"ldhName\":\"EXAMPLE.COM\",\"handle\":\"2336799_DOMAIN_COM-VRSN\",\"status\":[\"client delete prohibited\"],\"events\":[{\"eventAction\":\"registration\",\"eventDate\":\"1995-08-14T04:00:00Z\"}],\"nameservers\":[{\"ldhName\":\"A.IANA-SERVERS.NET\"}],\"secureDNS\":{\"delegationSigned\":true}}";
    using var client = new HttpClient(new RoutedHttpHandler(bootstrap, response));
    var result = DomainRdapLookup.LookupAsync("Example.COM", client).GetAwaiter().GetResult();
    Equal("EXAMPLE.COM", result.Domain);
    Equal("2336799_DOMAIN_COM-VRSN", result.Handle);
    Equal("2336799_DOMAIN_COM-VRSN", DomainRdapLookup.LookupAsync("example.xn--p1ai", client).GetAwaiter().GetResult().Handle);
    Equal("client delete prohibited", result.Status.Single());
    Equal(new RdapEvent("registration", "1995-08-14T04:00:00Z"), result.Events.Single());
    Equal("A.IANA-SERVERS.NET", result.Nameservers.Single());
    Equal(true, result.DnssecSigned);
}

static void CheckCveLookup()
{
    const string response = "{\"totalResults\":1,\"vulnerabilities\":[{\"cve\":{\"id\":\"CVE-2025-53770\",\"published\":\"2025-07-19T00:00:00Z\",\"lastModified\":\"2025-07-20T00:00:00Z\",\"descriptions\":[{\"lang\":\"en\",\"value\":\"SharePoint vulnerability\"}],\"metrics\":{\"cvssMetricV31\":[{\"cvssData\":{\"baseScore\":9.8,\"baseSeverity\":\"CRITICAL\",\"vectorString\":\"CVSS:3.1/AV:N\"}}]},\"cisaExploitAdd\":\"2025-07-20\"}}]}";
    using var client = new HttpClient(new StaticHttpHandler(response));
    var result = CveLookup.LookupAsync("CVE-2025-53770", client).GetAwaiter().GetResult();
    Equal(1, result.TotalResults);
    Equal("CVE-2025-53770", result.Results.Single().Id);
    Equal("CRITICAL", result.Results.Single().Severity);
    Equal(true, result.Results.Single().CisaExploited);
    Equal("ToolShell", result.Results.Single().Chains.Single().Name);
    Equal("CVE-2025-53771", result.Results.Single().Chains.Single().OtherCves.Single());
    foreach (var (name, id) in new[] { ("upload2shell", "CVE-2026-125396"), ("Upload 2 Shell", "CVE-2026-125396"), ("brotli2shell", "CVE-2026-111497"), ("Brotli 2 Shell", "CVE-2026-111497"), ("SSHole", "CVE-2026-123158"), ("escape2shell", "CVE-2026-128988"), ("IIS2Shell", "CVE-2026-142748"), ("react2shell", "CVE-2025-55182") })
        Equal(id, CveLookup.LookupAsync(name, client).GetAwaiter().GetResult().AliasIds?.Single());
    foreach (var (name, count) in new[] { ("halo2shell", 2), ("nginx2root", 5), ("Plex2Shell", 4) })
        Equal((name, count), (name, CveLookup.LookupAsync(name, client).GetAwaiter().GetResult().AliasIds?.Count() ?? 0));
}

static void CheckPortableUtilities()
{
    Equal(0d, Temperatures.Convert(32, "fahrenheit")["celsius"]);
    Equal("754", UnixPermissions.Calculate(new UnixPermissionSet(new(true, true, true), new(true, false, true), new(true, false, false))).Octal);
    Equal(true, SvgPlaceholder.Build(10, 20, 8, "#fff", "#000", true, "A&B").Contains("A&amp;B", StringComparison.Ordinal));
    Equal(8d, ExposureCalculators.WithNeutralDensity(1, 3));
    Equal(4d, ExposureCalculators.EquivalentShutter(1, 4, 8));
    Equal(true, ExposureCalculators.DepthOfField(50, 8, 3, "m", 0.03).NearMeters > 0);
}

static void CheckBase64Files()
{
    var directory = Path.Combine(Path.GetTempPath(), $"killertools-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    try
    {
        var source = Path.Combine(directory, "source.bin");
        File.WriteAllBytes(source, [0, 1, 2, 254, 255]);
        var encoded = Base64Files.Encode(source);
        Equal("AAEC/v8=", encoded.Base64);
        Equal(5, encoded.ByteLength);

        var destination = Path.Combine(directory, "decoded.bin");
        var decoded = Base64Files.Decode(destination, encoded.Base64);
        Equal(5, decoded.ByteLength);
        Equal(true, File.ReadAllBytes(destination).SequenceEqual(new byte[] { 0, 1, 2, 254, 255 }));
        Throws<IOException>(() => Base64Files.Decode(destination, encoded.Base64));
        Throws<FormatException>(() => Base64Files.Decode(Path.Combine(directory, "invalid.bin"), "not base64"));
    }
    finally
    {
        Directory.Delete(directory, true);
    }
}

static void CheckOtp()
{
    const string secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    Equal("755224", OtpTools.GenerateCode(secret, 0));
    Equal(true, OtpTools.VerifyCode(secret, 0, "755224"));
    Equal(false, OtpTools.VerifyCode(secret, 0, "000000"));
    var generated = OtpTools.GenerateSecret("Killer Tools", "user@example.com");
    Equal(32, generated.Secret.Length);
    Equal(true, generated.Secret.All(character => "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".Contains(character)));
    Equal(true, generated.Uri.StartsWith("otpauth://totp/Killer%20Tools:user%40example.com?issuer=Killer%20Tools&secret=", StringComparison.Ordinal));
}

static void CheckIdentifierGenerators()
{
    Equal("00000000-0000-0000-0000-000000000000", IdentifierGenerators.GenerateUuids("NIL", 1)[0]);
    Equal("9073926b-929f-31c2-abc9-fad77ae3e8eb", IdentifierGenerators.GenerateUuids("v3", 1, "example.com", "6ba7b810-9dad-11d1-80b4-00c04fd430c8")[0]);
    Equal("cfbff0d1-9375-5685-968c-48ce8b15ae17", IdentifierGenerators.GenerateUuids("v5", 1, "example.com", "6ba7b810-9dad-11d1-80b4-00c04fd430c8")[0]);
    Equal(true, Guid.TryParse(IdentifierGenerators.GenerateUuids("v4", 1)[0], out _));
    var ulid = IdentifierGenerators.GenerateUlids(1)[0];
    Equal(26, ulid.Length);
    Equal(true, ulid.All(character => "0123456789ABCDEFGHJKMNPQRSTVWXYZ".Contains(character)));
    // Most of a batch shares a millisecond, and still sorts in the order it was made.
    var batch = IdentifierGenerators.GenerateUlids(1000);
    Equal(true, batch.Zip(batch.Skip(1)).All(pair => string.CompareOrdinal(pair.First, pair.Second) < 0));
    Equal(true, batch.All(item => item.Length == 26));
}

static void CheckJwt()
{
    var result = JwtParser.Decode("eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJzdWIiOiJsb2NhbCIsInJvbGVzIjpbImFkbWluIl19.x");
    Equal("none", result.Header.GetProperty("alg").GetString());
    Equal("local", result.Payload.GetProperty("sub").GetString());
    Equal("Subject", result.PayloadClaims.Single(claim => (string)claim["claim"]! == "sub")["claimDescription"]);
    Equal(false, result.SignatureVerified);
}

static void CheckRsa()
{
    var pair = RsaKeyPairs.Generate(2048);
    Equal(true, pair.PublicKeyPem.Contains("BEGIN PUBLIC KEY", StringComparison.Ordinal));
    Equal(true, pair.PrivateKeyPem.Contains("BEGIN RSA PRIVATE KEY", StringComparison.Ordinal));
    using var rsa = System.Security.Cryptography.RSA.Create();
    rsa.ImportFromPem(pair.PrivateKeyPem);
    Equal(2048, rsa.KeySize);
}

static void CheckTextHashes()
{
    Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", TextHashes.Hash("abc", "SHA256"));
    Equal("18587dc2ea106b9a1563e32b3312421ca164c7f1f07bc922a9c83d77cea3a1e5d0c69910739025372dc14ac9642629379540c17e2a65b19d77aa511a9d00bb96", TextHashes.Hash("abc", "SHA3"));
    Equal("9c196e32dc0175f86f4b1cb89289d6619de6bee699e4c378e68309ed97a1a6ab", TextHashes.Hmac("abc", "key", "SHA256"));
    Equal("ungWv48Bz-pBQUDeXa4iI7ADYaOWF3qctBD_YfIAFa0", TextHashes.Hash("abc", "SHA256", "Base64url"));
}

static void CheckCryptoJsText()
{
    var vectors = new Dictionary<string, string>
    {
        ["AES"] = "U2FsdGVkX18d4wIIuTkHw/1yGxTmuPls/WkrkG1+dpA=",
        ["TripleDES"] = "U2FsdGVkX1/lW75QiWf2fn5DMExkn3XhTGzHyHbKIpo=",
        ["Rabbit"] = "U2FsdGVkX188DHu+QI2qI5bnjxYsRt4F",
        ["RC4"] = "U2FsdGVkX1/WxAb6+S0hDtDfUGbKgCY6",
    };
    foreach (var vector in vectors)
    {
        Equal("hello π", CryptoJsText.Decrypt(vector.Value, "secret", vector.Key));
        Throws<ArgumentException>(() => CryptoJsText.Encrypt("new", "secret", vector.Key));
    }
    Throws<ArgumentException>(() => CryptoJsText.Encrypt("new", "", "AES-GCM"));
    var encrypted = CryptoJsText.Encrypt("round trip π", "secret", "AES-GCM");
    Equal("round trip π", CryptoJsText.Decrypt(encrypted, "secret", "AES-GCM"));
    Throws<System.Security.Cryptography.CryptographicException>(() => CryptoJsText.Decrypt(encrypted, "wrong", "AES-GCM"));
    byte[] envelope = Convert.FromBase64String(encrypted[4..]);
    envelope[^1] ^= 1;
    Throws<System.Security.Cryptography.CryptographicException>(() => CryptoJsText.Decrypt("kt1:" + Convert.ToBase64String(envelope), "secret", "AES-GCM"));
}

static void CheckBcrypt()
{
    const string bcryptJsHash = "$2b$04$abcdefghijklmnopqrstuuSOK8qq7pwSzIsE/gr5lck387Zp7ucXu";
    Equal(true, PasswordBcrypt.Verify("private", bcryptJsHash));
    Equal(false, PasswordBcrypt.Verify("wrong", bcryptJsHash));
    Throws<FormatException>(() => PasswordBcrypt.Verify("private", bcryptJsHash.Replace("$04$", "$15$")));
    var hash = PasswordBcrypt.Hash("private", 4);
    Equal(true, PasswordBcrypt.Verify("private", hash));

    // bcrypt reads 72 bytes, so a longer value still works, with a warning. The euro sign is three bytes.
    foreach (var value in new[] { "", "private", new string('A', 72), new string('€', 24) })
        Equal(null, PasswordBcrypt.LengthWarning(value));
    foreach (var (value, bytes) in new[] { (new string('A', 73), 73), (new string('€', 25), 75) })
        Equal($"bcrypt reads only the first 72 bytes, and this value has {bytes}. Anything after them isn't checked, so another value that starts with the same 72 bytes matches too.", PasswordBcrypt.LengthWarning(value));
    var longHash = PasswordBcrypt.Hash(new string('A', 72) + "11111111", 4);
    Equal(true, PasswordBcrypt.Verify(new string('A', 72) + "99999999", longHash));
    Equal(false, PasswordBcrypt.Verify(new string('A', 71) + "B11111111", longHash));
}

static void CheckPasswordStrength()
{
    Equal(26, PasswordStrength.GetCharsetLength("abcdefghijklmnopqrstuvwxyz"));
    Equal(94, PasswordStrength.GetCharsetLength("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_"));
    var result = PasswordStrength.Analyze("Secret123!");
    Equal(94, result.CharsetLength);
    Equal(10, result.PasswordLength);
    Equal(true, result.Entropy > 0);
    Equal(true, result.CrackDurationFormatted.Length > 0);
}

static void CheckPasswordGeneration()
{
    Equal(7776, PasswordGenerator.WordCount);
    var random = PasswordGenerator.GenerateRandom(32, true, true, true, true, true, true);
    Equal(32, random.Length);
    Equal(true, random.Any(char.IsUpper));
    Equal(true, random.Any(char.IsLower));
    Equal(true, random.Any(char.IsDigit));
    Equal(true, random.Any(character => "!@#$%^&*()-_=+<>?".Contains(character)));
    Equal(false, random.Any(character => "0O1lI|`'\".,;:{}[]()\\/".Contains(character)));
    var passphrase = PasswordGenerator.GeneratePassphrase(6, "-", true, true).Split('-');
    Equal(7, passphrase.Length);
    Equal(true, passphrase.Take(6).All(word => char.IsUpper(word[0])));
    Equal(true, passphrase[6].Length == 2 && passphrase[6].All(char.IsDigit));
    Equal(true, System.Text.RegularExpressions.Regex.IsMatch(PasswordGenerator.GeneratePronounceable(20, true), "^[bcdfghjkmnpqrstvwxz][aeiouy](?:[bcdfghjkmnpqrstvwxz][aeiouy]){8}[0-9]{2}$"));
    Equal(true, System.Text.RegularExpressions.Regex.IsMatch(PasswordGenerator.GenerateFormatted(20, "hex"), "^[0-9a-f]{20}$"));
    Equal(true, Guid.TryParse(PasswordGenerator.GenerateFormatted(20, "uuid"), out _));
}

static void CheckBip39()
{
    Throws<FormatException>(() => Bip39.EntropyToMnemonic(new string('0', 16)));
    foreach (var (bytes, lastWord) in new[] { (16, "about"), (20, "address"), (24, "agent"), (28, "admit"), (32, "art") })
    {
        var entropy = new string('0', bytes * 2);
        var phrase = string.Join(" ", Enumerable.Repeat("abandon", bytes * 3 / 4 - 1).Append(lastWord));
        Equal(phrase, Bip39.EntropyToMnemonic(entropy));
        Equal(entropy, Bip39.MnemonicToEntropy(phrase));
        foreach (var language in Bip39.Languages)
            Equal(entropy, Bip39.MnemonicToEntropy(Bip39.EntropyToMnemonic(entropy, language), language));
    }
    Equal(32, Bip39.GenerateEntropy().Length);
}

static void CheckBoundedMath()
{
    Equal(14d, BoundedMath.Evaluate("2 + 3 * 4"));
    Equal(14d, BoundedMath.Evaluate("sqrt(81) + max(2, 5)"));
    Equal(1d, BoundedMath.Evaluate("sin(pi / 2)"));
    Equal(1024d, BoundedMath.Evaluate("2^10"));
    Throws<FormatException>(() => BoundedMath.Evaluate("2^13"));
    Throws<FormatException>(() => BoundedMath.Evaluate("unknown(1)"));
}

static void CheckFilmReciprocity()
{
    Equal(41, FilmReciprocity.List().Count);
    Equal("HP5 Plus", FilmReciprocity.List()[0].Name);
    var adjusted = FilmReciprocity.Calculate("ilford-hp5", 10);
    Equal(System.Math.Pow(10, 1.31), adjusted.AdjustedSeconds);
    Equal(false, adjusted.NoFailure);
    var acros = FilmReciprocity.Calculate("fuji-acros100ii", 120);
    Equal(120d, acros.AdjustedSeconds);
    Equal(true, acros.NoFailure);
}

static void CheckFilmDevelopment()
{
    Equal(10, FilmDevelopment.Developers.Count);
    Equal(58, FilmDevelopment.Films.Count);
    Equal("D-76", FilmDevelopment.Developers.Single(item => item.Id == "d76").Name);
    var result = FilmDevelopment.Calculate("Ilford HP5 Plus", "d76");
    Equal(450d, result.BaseSeconds);
    Equal(450d, result.FinalSeconds);
    Equal("7m 30s", result.DisplayTime);
    Equal(500d, result.DevMl);
    Equal(0d, result.WaterMl);
    Equal("bw", result.Process);
    Equal("Ilford HP5 Plus technical information, November 2018", result.Source);
    Equal(0, result.Warnings.Length);
    Throws<KeyNotFoundException>(() => FilmDevelopment.Calculate("Unknown", "d76"));

    // Typed from the makers' data sheets, in minutes. Each dilution has its own time.
    foreach (var (film, developer, dilution, minutes) in new[]
    {
        ("Ilford HP5 Plus", "d76", 1, 11), ("Ilford HP5 Plus", "rodinal", 0, 6), ("Ilford HP5 Plus", "rodinal", 1, 11), ("Ilford HP5 Plus", "hc110", 2, 2.5),
        ("Ilford FP4 Plus", "microphen", 2, 14), ("Ilford Delta 3200", "ddx", 0, 9.5), ("Kodak Tri-X 400", "d76", 0, 6.75), ("Kodak Tri-X 400", "d76", 1, 9.75),
        ("Kodak Tri-X 400", "hc110", 0, 3.75), ("Kodak T-MAX P3200", "xtol", 1, 18.5), ("Fujifilm Neopan Acros II", "d76", 1, 10.5), ("Fujifilm Neopan 1600", "microphen", 0, 3.25),
        ("Rollei RPX 25", "d76", 1, 8), ("Fomapan 100", "d76", 0, 6.5), ("Kodak Portra 400", "c41", 0, 3.25), ("Kodak Ektachrome E100", "e6", 0, 6),
    })
        Equal(minutes * 60, FilmDevelopment.Calculate(film, developer, dilution).BaseSeconds);

    // A dilution without a time says so, names the ones that have one, and still takes a time of its own.
    static string Refusal(string film, string developer, int? dilution = null)
    {
        try { FilmDevelopment.Calculate(film, developer, dilution); return ""; }
        catch (InvalidOperationException exception) { return exception.Message; }
    }
    Equal("No data sheet has a time for Ilford HP5 Plus in HC-110, Dil. H (1+63). There is a time for Dil. B (1+31) and Dil. A (1+15). A base development time is required for this combination.", Refusal("Ilford HP5 Plus", "hc110", 1));
    Equal("No data sheet has a time for Rollei RPX 25 in D-76, Stock. There is a time for 1+1. A base development time is required for this combination.", Refusal("Rollei RPX 25", "d76"));
    Equal("No data sheet has a time for Adox HR-50 in D-76, Stock. The maker of Adox HR-50 advises against D-76. A base development time is required for this combination.", Refusal("Adox HR-50", "d76"));
    var own = FilmDevelopment.Calculate("Ilford HP5 Plus", "hc110", 1, baseSeconds: 600);
    Equal(600d, own.FinalSeconds);
    Equal(null, own.Source);

    // The makers warn about short times in a tank. Color processes have short times of their own.
    Equal("Development times under 5 minutes can be uneven.", FilmDevelopment.Calculate("Kodak Tri-X 400", "hc110").Warnings.Single());
    Equal(0, FilmDevelopment.Calculate("Ilford HP5 Plus", "hc110").Warnings.Length);
    Equal(1, FilmDevelopment.Calculate("Ilford HP5 Plus", "hc110", temperatureC: 21).Warnings.Length);
    Equal(0, FilmDevelopment.Calculate("Kodak Portra 400", "c41").Warnings.Length);
    Equal("The maker of Adox HR-50 advises against D-76.", FilmDevelopment.Calculate("Adox HR-50", "d76", baseSeconds: 600).Warnings.Single());
    Equal("Rodinal leaflet 1106, a&o imaging solutions", FilmDevelopment.Calculate("Fujifilm Neopan 400", "rodinal").Source);

    foreach (var film in FilmDevelopment.Films)
    {
        Equal(true, film.Source.Length > 0 && film.Times.Values.Any(times => times.Any(seconds => seconds is not null)));
        foreach (var (developer, times) in film.Times)
            Equal(FilmDevelopment.Developers.Single(item => item.Id == developer).Dilutions.Length, times.Length);
    }

    foreach (var (seconds, shown) in new[] { (29.4, "29s"), (59.4, "59s"), (59.5, "1m"), (60d, "1m"), (119.4, "1m 59s"), (119.7, "2m"), (390d, "6m 30s"), (3599.6, "60m") })
        Equal(shown, FilmDevelopment.Calculate("Ilford HP5 Plus", "d76", baseSeconds: seconds).DisplayTime);

    // Black and white film has no color process, with or without a time of its own.
    foreach (var developer in new[] { "c41", "e6" })
        foreach (var seconds in new double?[] { null, 195 })
        {
            var refusal = "";
            try { FilmDevelopment.Calculate("Ilford HP5 Plus", developer, baseSeconds: seconds, temperatureC: 38); }
            catch (InvalidOperationException exception) { refusal = exception.Message; }
            Equal(true, refusal.StartsWith("Ilford HP5 Plus is black and white film", StringComparison.Ordinal));
        }
    // XP2 Super is black and white film made for C-41, and color film takes a time of its own in any developer.
    Equal(195d, FilmDevelopment.Calculate("Ilford XP2 Super", "c41", temperatureC: 38).FinalSeconds);
    Equal(300d, FilmDevelopment.Calculate("Fujifilm Velvia 50", "c41", baseSeconds: 300, temperatureC: 38).FinalSeconds);
}

static void CheckHtmlAndDiff()
{
    Equal("&lt;a title=&quot;x&quot;&gt;Tom &amp; Jerry&#39;s&lt;/a&gt;", HtmlEntities.Escape("<a title=\"x\">Tom & Jerry's</a>"));
    Equal("<a title=\"x\">Tom & Jerry's</a>", HtmlEntities.Unescape("&lt;a title=&quot;x&quot;&gt;Tom &amp; Jerry&#39;s&lt;/a&gt;"));

    var difference = TextDiff.Compare("one\ntwo\nthree", "one\nnew\nthree");
    Equal(false, difference.Equal);
    Equal(1, difference.Added);
    Equal(1, difference.Removed);
    Equal(new TextDiffLine("context", "one"), difference.Lines[0]);
    Equal(new TextDiffLine("remove", "two"), difference.Lines[1]);
    Equal(new TextDiffLine("add", "new"), difference.Lines[2]);
}

static void CheckMarkdown()
{
    Equal("<h1>Hello</h1>\n<ul>\n<li>one</li>\n<li>two with <strong>bold</strong></li>\n</ul>\n", MarkdownHtml.Convert("# Hello\n\n- one\n- two with **bold**"));
    Equal("<p><a href=\"https://example.com\">link</a></p>\n<blockquote>\n<p>quoted <code>code</code></p>\n</blockquote>\n", MarkdownHtml.Convert("[link](https://example.com)\n\n> quoted `code`"));
}

static void CheckMarkdownSafety()
{
    Equal("<p>&lt;script&gt;alert(1)&lt;/script&gt;</p>\n", MarkdownHtml.Convert("<script>alert(1)</script>"));
    Equal("<p>a &lt;img src=x onerror=alert(1)&gt; b</p>\n", MarkdownHtml.Convert("a <img src=x onerror=alert(1)> b"));
    Equal("<p>click</p>\n", MarkdownHtml.Convert("[click](javascript:alert(1))"));
    Equal("<p>click</p>\n", MarkdownHtml.Convert("[click](JavaScript:alert(1))"));
    Equal("<p>x</p>\n", MarkdownHtml.Convert("![x](data:image/svg+xml,abc)"));
    Equal("<p>javascript:alert(1)</p>\n", MarkdownHtml.Convert("<javascript:alert(1)>"));
    Equal("<p><a href=\"mailto:a@example.com\">mail</a> <a href=\"http://example.com\">web</a></p>\n", MarkdownHtml.Convert("[mail](mailto:a@example.com) [web](http://example.com)"));
    Equal("<p><img src=\"https://example.com/a.png\" alt=\"pic\" /></p>\n", MarkdownHtml.Convert("![pic](https://example.com/a.png)"));
}

static void CheckGifSearch()
{
    const string response = "{\"data\":[{\"id\":\"abc\",\"title\":\"Test GIF\",\"images\":{\"fixed_height_small\":{\"url\":\"https://images.example/preview.gif\"},\"original\":{\"url\":\"https://images.example/full.gif\"}}}]}";
    using var client = new HttpClient(new StaticHttpHandler(response));
    Equal(new GifSearchResult("abc", "Test GIF", "https://images.example/preview.gif", "https://images.example/full.gif"), GifSearch.SearchAsync("test", 1, client).GetAwaiter().GetResult().Single());
}

static void CheckTextConversions()
{
    Equal("aMOp", Base64Text.Encode("hé"));
    Equal("hé", Base64Text.Decode("aMOp"));
    Equal("01000001", AsciiBinary.Encode("A"));
    Equal("A", AsciiBinary.Decode("01000001"));
    Equal("MCMXCIX", RomanNumerals.FromArabic(1999));
    Equal(1999, RomanNumerals.ToArabic("MCMXCIX"));
    Equal("Sierra Oscar Sierra", NatoAlphabet.Convert("SOS"));
    Equal("ff", IntegerBases.Convert("255", 10, 16));
    Equal("100000000000000000000000000000000", IntegerBases.Convert("100000000", 16, 2));
}

static void CheckTextStatistics()
{
    Equal(new TextStatisticsResult(0, 0, 0, 0), TextStatistics.Calculate(string.Empty));
    Equal(new TextStatisticsResult(11, 2, 1, 11), TextStatistics.Calculate("hello world"));
    Equal(new TextStatisticsResult(4, 2, 2, 5), TextStatistics.Calculate("a\r\né"));
    Equal(new TextStatisticsResult(3, 1, 1, 3), TextStatistics.Calculate(" a "));
}

static void CheckUnicodeEntities()
{
    Equal("&#65;&#38;", UnicodeEntities.Encode("A&"));
    Equal("A&", UnicodeEntities.Decode("&#65;&#38;"));
    Equal("text &#999999;", UnicodeEntities.Decode("text &#999999;"));
}

static void CheckPercentages()
{
    Equal("50", Percentages.Of(25, 200));
    Equal("25%", Percentages.Ratio(1, 4));
    Equal("+20%", Percentages.Change(10, 12));
    Equal("-20%", Percentages.Change(10, 8));
    Equal(string.Empty, Percentages.Ratio(1, 0));
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"Expected {expected}, received {actual}.");
    }
}

static void Throws<T>(Action action) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}

sealed class StaticHttpHandler(string content) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
    {
        Content = new StringContent(content),
    });
}

sealed class PerHostHandler(Dictionary<string, string?> answers) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => answers[request.RequestUri!.Host] is { } content
        ? Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(content) })
        : throw new HttpRequestException("No route to host");
}

/// <summary>Answers by full address. The text of a 3xx answer is where it leads.</summary>
sealed class ScriptedHandler(Dictionary<string, (int Status, string Text)> answers, List<string> asked) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!.AbsoluteUri;
        asked.Add(address);
        if (!answers.TryGetValue(address, out var answer)) throw new HttpRequestException("Not expected: " + address);
        var response = new HttpResponseMessage((System.Net.HttpStatusCode)answer.Status) { Content = new StringContent(answer.Text) };
        if (answer.Status is >= 300 and < 400) response.Headers.Location = new Uri(answer.Text);
        return Task.FromResult(response);
    }
}

sealed class RoutedHttpHandler(string bootstrap, string lookup) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
    {
        Content = new StringContent(request.RequestUri?.Host == "data.iana.org" ? bootstrap : lookup),
    });
}
