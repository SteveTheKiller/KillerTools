namespace KillerTools.Engine.Reference;

internal static class LookupOrder
{
    /// <summary>
    /// Puts the entry whose number or code is exactly the query first, then the ones whose code begins with it, then
    /// every other match. Entries of the same rank keep the catalog's order.
    /// </summary>
    public static IEnumerable<T> CodesFirst<T>(this IEnumerable<T> matches, string query, Func<T, string[]> codes) => matches.OrderBy(entry =>
    {
        var own = codes(entry);
        return own.Any(code => code.Equals(query, StringComparison.OrdinalIgnoreCase)) ? 0
            : own.Any(code => code.StartsWith(query, StringComparison.OrdinalIgnoreCase)) ? 1 : 2;
    });
}
