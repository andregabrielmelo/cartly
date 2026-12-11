using System.Text.Json;

namespace Cartly.Web.ResponseShaping;

/// <summary>
/// Reads a GET's <c>fields</c> query parameter: a comma-separated list of the response record's
/// own top-level properties, by their JSON names in any case (<c>id,name,updatedAtUtc</c>). The
/// <c>id</c> always comes back; nested names (<c>items.name</c>) aren't accepted (ADR 039).
/// </summary>
public static class FieldsParameter
{
    /// <summary>The property every resource always returns, whatever <c>fields</c> names.</summary>
    public const string AlwaysIncluded = "id";

    /// <summary>
    /// The JSON names <paramref name="value"/> selects on <typeparamref name="TRecord"/>, plus
    /// <c>id</c>: <c>null</c> when it's empty (every property), and <c>false</c> when a name isn't
    /// one of the record's properties.
    /// </summary>
    public static bool TryParse<TRecord>(string? value, out IReadOnlySet<string>? names)
    {
        names = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var properties = PropertiesOf<TRecord>();
        var selected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var requested in value.Split(',', StringSplitOptions.TrimEntries))
        {
            var property = properties.FirstOrDefault(candidate =>
                string.Equals(candidate, requested, StringComparison.OrdinalIgnoreCase)
            );
            if (property is null)
            {
                return false;
            }
            selected.Add(property);
        }
        if (properties.Contains(AlwaysIncluded))
        {
            selected.Add(AlwaysIncluded);
        }
        names = selected;
        return true;
    }

    /// <summary>Whether <paramref name="value"/> is empty or names only the record's properties.</summary>
    public static bool IsValid<TRecord>(string? value) => TryParse<TRecord>(value, out _);

    /// <summary>The accepted names, for validation messages and the API's docs: <c>id, name, store</c>.</summary>
    public static string Describe<TRecord>() => string.Join(", ", PropertiesOf<TRecord>());

    // The names the response is written with: FastEndpoints and ASP.NET Core write camelCase, as
    // JsonSerializerOptions.Web does.
    private static IReadOnlyList<string> PropertiesOf<TRecord>() =>
        [
            .. JsonSerializerOptions
                .Web.GetTypeInfo<TRecord>()
                .Properties.Select(property => property.Name),
        ];
}
