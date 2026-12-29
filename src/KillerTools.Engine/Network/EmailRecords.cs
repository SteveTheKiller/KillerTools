using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace KillerTools.Engine.Network;

// Builds SPF (RFC 7208) and DMARC (RFC 7489) records. Anything that would make a record invalid is refused.
public static partial class EmailRecords
{
    private const int MaximumSpfLookups = 10;

    // The services on the website, under the names people write, without spaces, signs and capitals.
    private static readonly Dictionary<string, string> Services = new(StringComparer.Ordinal)
    {
        ["microsoft365"] = "spf.protection.outlook.com", ["microsoft"] = "spf.protection.outlook.com", ["office365"] = "spf.protection.outlook.com",
        ["m365"] = "spf.protection.outlook.com", ["o365"] = "spf.protection.outlook.com", ["exchangeonline"] = "spf.protection.outlook.com", ["outlook"] = "spf.protection.outlook.com",
        ["google"] = "_spf.google.com", ["googleworkspace"] = "_spf.google.com", ["gmail"] = "_spf.google.com", ["gsuite"] = "_spf.google.com",
        ["sendgrid"] = "sendgrid.net", ["mailchimp"] = "spf.mandrillapp.com", ["mandrill"] = "spf.mandrillapp.com", ["mailchimpmandrill"] = "spf.mandrillapp.com",
        ["mailgun"] = "mailgun.org", ["amazonses"] = "amazonses.com", ["ses"] = "amazonses.com", ["awsses"] = "amazonses.com",
        ["zoho"] = "zoho.com", ["zohomail"] = "zoho.com", ["postmark"] = "spf.mtasv.net", ["proton"] = "_spf.protonmail.ch", ["protonmail"] = "_spf.protonmail.ch",
        ["fastmail"] = "spf.messagingengine.com", ["hubspot"] = "_spf.hubspot.com", ["zendesk"] = "mail.zendesk.com", ["freshdesk"] = "email.freshdesk.com",
        ["salesforce"] = "_spf.salesforce.com", ["mimecast"] = "_netblocks.mimecast.com",
    };

    public static string BuildSpf(IEnumerable<string> providers, IEnumerable<string> ipAddresses, string enforcement)
    {
        if (enforcement is not ("-all" or "~all" or "?all")) throw new ArgumentException("An SPF record ends with -all, ~all or ?all.", nameof(enforcement));
        var senders = providers.Select(Sender).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (senders.Length > MaximumSpfLookups)
            throw new FormatException($"SPF allows {MaximumSpfLookups} DNS lookups, and these {senders.Length} senders need at least one each. Leave some out.");
        return string.Join(' ', ["v=spf1", .. senders, .. ipAddresses.Select(Address).Distinct(StringComparer.OrdinalIgnoreCase), enforcement]);
    }

    /// <summary>The DNS lookups a record needs by itself. A receiver adds those of the records it includes, and gives up after ten.</summary>
    public static int CountSpfLookups(string record) => LookupTerm().Count(record);

    public static string BuildDmarc(string policy, string subdomainPolicy, int percentage, IEnumerable<string> ruaEmails, IEnumerable<string> rufEmails, string adkim, string aspf)
    {
        if (!IsPolicy(policy)) throw new ArgumentException("The policy is reject, quarantine or none.", nameof(policy));
        if (subdomainPolicy.Length > 0 && !IsPolicy(subdomainPolicy)) throw new ArgumentException("The subdomain policy is reject, quarantine, none or empty.", nameof(subdomainPolicy));
        if (percentage is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(percentage), "The percentage is a number from 0 to 100.");
        if (adkim is not ("" or "r" or "s")) throw new ArgumentException("The DKIM alignment is s, r or empty.", nameof(adkim));
        if (aspf is not ("" or "r" or "s")) throw new ArgumentException("The SPF alignment is s, r or empty.", nameof(aspf));

        var parts = new List<string> { $"v=DMARC1; p={policy}" };
        if (subdomainPolicy.Length > 0) parts.Add($"sp={subdomainPolicy}");
        if (percentage < 100) parts.Add($"pct={percentage}");
        AddAddresses(parts, "rua", ruaEmails);
        AddAddresses(parts, "ruf", rufEmails);
        if (adkim.Length > 0) parts.Add($"adkim={adkim}");
        if (aspf.Length > 0) parts.Add($"aspf={aspf}");
        return string.Join("; ", parts);
    }

    private static string Sender(string provider)
    {
        var text = provider.Trim();
        if (Services.TryGetValue(NotNameCharacter().Replace(text, "").ToLowerInvariant(), out var domain)
            && !text.Contains(':', StringComparison.Ordinal) && !text.Contains('.', StringComparison.Ordinal)) return $"include:{domain}";

        var match = Mechanism().Match(text);
        if (match.Success)
        {
            var name = match.Groups["name"].Value;
            var target = match.Groups["domain"];
            var needsDomain = name is "include" or "exists";
            var hasPrefix = match.Groups["v4"].Success || match.Groups["v6"].Success;
            if ((target.Success ? IsSpfDomain(target.Value) : !needsDomain)
                && !(needsDomain && hasPrefix)
                && IsPrefix(match.Groups["v4"], 32) && IsPrefix(match.Groups["v6"], 128)) return text;
        }
        throw new FormatException($"\"{provider}\" is not a mail service I know or an SPF term. Use a name such as Microsoft 365, Google Workspace, SendGrid or Amazon SES, or a term such as include:example.com, a or mx.");
    }

    private static bool IsPrefix(Group group, int maximum) =>
        !group.Success || int.TryParse(group.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var length) && length <= maximum;

    private static bool IsSpfDomain(string value) => IsDomain(Macro().Replace(value, "x"));

    private static bool IsDomain(string value) => value.Length <= 253 && DomainName().IsMatch(value);

    private static string Address(string value)
    {
        var text = value.Trim();
        var slash = text.IndexOf('/', StringComparison.Ordinal);
        var address = slash < 0 ? text : text[..slash];
        var prefix = slash < 0 ? null : text[(slash + 1)..];
        // An IPv4 address has to read back the same, because "1" and "010.0.0.1" are parsed too. A scope or brackets don't belong in a record.
        if (!address.Contains('%', StringComparison.Ordinal) && !address.Contains('[', StringComparison.Ordinal) && IPAddress.TryParse(address, out var parsed))
        {
            var isV6 = parsed.AddressFamily == AddressFamily.InterNetworkV6;
            if ((isV6 || parsed.ToString() == address)
                && (prefix is null || int.TryParse(prefix, NumberStyles.None, CultureInfo.InvariantCulture, out var length) && length <= (isV6 ? 128 : 32)))
                return $"{(isV6 ? "ip6" : "ip4")}:{text}";
        }
        throw new FormatException($"\"{value}\" is not an IP address or range, such as 203.0.113.5 or 203.0.113.0/24.");
    }

    private static bool IsPolicy(string value) => value is "reject" or "quarantine" or "none";

    private static void AddAddresses(List<string> parts, string tag, IEnumerable<string> addresses)
    {
        var value = string.Join(',', addresses.Select(ReportAddress));
        if (value.Length > 0) parts.Add($"{tag}={value}");
    }

    private static string ReportAddress(string value)
    {
        var address = value.Trim();
        if (address.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) address = address[7..];
        var match = Email().Match(address);
        if (!match.Success || !IsDomain(match.Groups[1].Value)) throw new FormatException($"\"{value}\" is not an email address.");
        return $"mailto:{address}";
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]")] private static partial Regex NotNameCharacter();
    [GeneratedRegex(@"\A(?<name>include|exists|a|mx)(?::(?<domain>[^\s/]+))?(?:/(?<v4>[0-9]+))?(?://(?<v6>[0-9]+))?\z")] private static partial Regex Mechanism();
    [GeneratedRegex(@"(?<!\S)[-+~?]?(?:(?:include|exists):|redirect=|(?:a|mx|ptr)(?=[:/\s]|\z))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex LookupTerm();
    [GeneratedRegex(@"%\{[slodiphcrtv][0-9]*r?[.\-+,/_=]*\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex Macro();
    [GeneratedRegex(@"\A(?:[a-z0-9_](?:[a-z0-9_-]{0,61}[a-z0-9_])?\.)+(?![0-9]+\z)[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex DomainName();
    // An address can carry a size limit for its reports, such as !10m.
    [GeneratedRegex(@"\A[a-z0-9.#$&'*+/=?^_`{|}~-]+@([^@!]+)(?:![0-9]+[kmgt]?)?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex Email();
}
