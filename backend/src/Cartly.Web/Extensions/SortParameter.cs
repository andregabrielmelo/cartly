using Cartly.UseCases.Sorting;

namespace Cartly.Web.Extensions;

/// <summary>
/// Reads a collection's <c>sort</c> query parameter: a field name, ascending (<c>name</c>), or
/// descending with a leading minus (<c>-name</c>). The fields are the names of the query's own
/// enum, in any case (<c>UserSortField</c>, <c>ShoppingListSortField</c>).
/// </summary>
public static class SortParameter
{
    /// <summary>
    /// <paramref name="value"/> as a <see cref="SortOrder{TField}"/>: <c>null</c> when it's
    /// empty (the query's default order), and <c>false</c> when it names no field.
    /// </summary>
    public static bool TryParse<TField>(string? value, out SortOrder<TField>? order)
        where TField : struct, Enum
    {
        order = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }
        var text = value.Trim();
        var descending = text.StartsWith('-');
        var name = descending ? text[1..] : text;
        // Names only: Enum.TryParse would also accept numbers ("1") and lists ("id,name").
        var field = Enum.GetNames<TField>()
            .FirstOrDefault(candidate =>
                string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)
            );
        if (field is null)
        {
            return false;
        }
        order = new SortOrder<TField>(Enum.Parse<TField>(field), descending);
        return true;
    }

    /// <summary>Whether <paramref name="value"/> is empty or names one of the fields.</summary>
    public static bool IsValid<TField>(string? value)
        where TField : struct, Enum => TryParse<TField>(value, out _);

    /// <summary>The accepted values, for validation messages and the API's docs: <c>id, -id, name, -name</c>.</summary>
    public static string Describe<TField>()
        where TField : struct, Enum =>
        string.Join(
            ", ",
            Enum.GetNames<TField>()
                .Select(name => name.ToLowerInvariant())
                .SelectMany(name => new[] { name, "-" + name })
        );
}
