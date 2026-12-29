namespace KillerTools.Engine.Network;

public sealed record ParsedUrl(string Protocol, string Hostname, string Port, string Username, string Password, string Pathname, string Search, string Hash, IReadOnlyList<string[]> SearchParams);

public static class UrlParser
{
    public static ParsedUrl Parse(string value)
    {
        // .NET also takes a path such as C:\a.txt for a file address.
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !value.TrimStart().StartsWith($"{uri.Scheme}:", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Invalid URL.");
        }

        // Without a double slash, as in mailto: and tel:, everything up to the question mark is the path.
        var rest = value.TrimStart()[(uri.Scheme.Length + 1)..];
        var opaque = !rest.StartsWith("//", StringComparison.Ordinal) && uri.Scheme is not ("http" or "https" or "ws" or "wss" or "ftp" or "file");
        if (!opaque && uri.Host.Length == 0 && uri.Scheme != "file") throw new ArgumentException("Invalid URL.");
        var userInfo = opaque ? [] : uri.UserInfo.Split(':', 2);
        var query = uri.Query;
        var parameters = query.Length == 0
            ? []
            : query[1..].Split('&').Select(pair =>
            {
                var parts = pair.Split('=', 2);
                return new[] { Decode(parts[0]), parts.Length == 2 ? Decode(parts[1]) : string.Empty };
            }).ToArray();
        return new ParsedUrl(
            $"{uri.Scheme}:", opaque ? string.Empty : uri.HostNameType == UriHostNameType.IPv6 ? uri.Host : uri.IdnHost, opaque || uri.IsDefaultPort ? string.Empty : uri.Port.ToString(),
            userInfo.Length > 0 ? userInfo[0] : string.Empty, userInfo.Length > 1 ? userInfo[1] : string.Empty,
            opaque ? rest.Split('?', '#')[0].TrimEnd() : uri.AbsolutePath.StartsWith('/') ? uri.AbsolutePath : "/" + uri.AbsolutePath, query, uri.Fragment, parameters);
    }

    private static string Decode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));
}
