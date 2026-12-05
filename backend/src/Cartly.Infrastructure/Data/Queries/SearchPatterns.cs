namespace Cartly.Infrastructure.Data.Queries;

/// <summary>
/// Search text for the list query services' <c>ILIKE</c> filters, which are written in SQL as
/// <c>unaccent(column) ILIKE '%' || unaccent({n}) || '%' ESCAPE '\'</c>.
/// </summary>
internal static class SearchPatterns
{
    /// <summary>
    /// <paramref name="text"/> as a literal inside a <c>LIKE</c> pattern: trimmed, with the escape
    /// character escaped first, then <c>%</c> and <c>_</c>, so each matches itself. The SQL adds the
    /// surrounding <c>%</c>s. Empty for blank text, which the SQL reads as "every row".
    /// </summary>
    public static string Literal(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? string.Empty
            : text.Trim()
                .Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal);
}
