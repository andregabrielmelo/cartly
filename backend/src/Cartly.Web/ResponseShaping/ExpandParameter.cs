using System.Text.Json;

namespace Cartly.Web.ResponseShaping;

/// <summary>
/// Reads a GET's <c>expand</c> query parameter: a comma-separated list of the relations a resource
/// documents, the names of the query's own <c>[Flags]</c> enum in camelCase and in any case
/// (<c>owner,members</c>; <c>ShoppingListExpansions</c>). No nesting (<c>owner.name</c>), numbers
/// or <c>none</c> (ADR 039).
/// </summary>
public static class ExpandParameter
{
    /// <summary>
    /// <paramref name="value"/> as the enum's flags: none when it's empty, and <c>false</c> when it
    /// names something else.
    /// </summary>
    public static bool TryParse<TExpansions>(string? value, out TExpansions expansions)
        where TExpansions : struct, Enum
    {
        expansions = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        ulong flags = 0;
        foreach (var requested in value.Split(',', StringSplitOptions.TrimEntries))
        {
            // Names only: Enum.TryParse would also accept numbers ("1").
            var name = Names<TExpansions>()
                .FirstOrDefault(candidate =>
                    string.Equals(candidate, requested, StringComparison.OrdinalIgnoreCase)
                );
            if (name is null)
            {
                return false;
            }
            flags |= Convert.ToUInt64(
                Enum.Parse<TExpansions>(name),
                System.Globalization.CultureInfo.InvariantCulture
            );
        }
        expansions = (TExpansions)Enum.ToObject(typeof(TExpansions), flags);
        return true;
    }

    /// <summary>Whether <paramref name="value"/> is empty or names only documented relations.</summary>
    public static bool IsValid<TExpansions>(string? value)
        where TExpansions : struct, Enum => TryParse<TExpansions>(value, out _);

    /// <summary>The accepted names, for validation messages and the API's docs: <c>owner, members</c>.</summary>
    public static string Describe<TExpansions>()
        where TExpansions : struct, Enum =>
        string.Join(", ", Names<TExpansions>().Select(JsonNamingPolicy.CamelCase.ConvertName));

    /// <summary>
    /// The JSON names of the relations set in <paramref name="expansions"/>, which <c>fields</c>
    /// keeps even when it doesn't list them (<c>owner</c>).
    /// </summary>
    public static string[] NamesOf<TExpansions>(TExpansions expansions)
        where TExpansions : struct, Enum =>
        [
            .. Names<TExpansions>()
                .Where(name => expansions.HasFlag(Enum.Parse<TExpansions>(name)))
                .Select(JsonNamingPolicy.CamelCase.ConvertName),
        ];

    // Every named relation, without the empty flag (None).
    private static IEnumerable<string> Names<TExpansions>()
        where TExpansions : struct, Enum =>
        Enum.GetValues<TExpansions>()
            .Where(flag =>
                Convert.ToUInt64(flag, System.Globalization.CultureInfo.InvariantCulture) != 0
            )
            .Select(flag => flag.ToString());
}
