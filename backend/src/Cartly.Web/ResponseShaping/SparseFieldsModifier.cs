using System.Text.Json.Serialization.Metadata;

namespace Cartly.Web.ResponseShaping;

/// <summary>
/// A <see cref="JsonTypeInfo"/> modifier for the response serializers: when the current request
/// selected fields of a record (<see cref="FieldSelection"/>), the properties of that exact type it
/// didn't select aren't written. Other types, nested records and the page around the items
/// included, are written whole, as is every response of a request that selected nothing.
/// </summary>
public sealed class SparseFieldsModifier(IHttpContextAccessor httpContextAccessor)
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    public void Modify(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        var type = typeInfo.Type;
        foreach (var property in typeInfo.Properties)
        {
            var name = property.Name;
            var original = property.ShouldSerialize;
            property.ShouldSerialize = (owner, value) =>
                Selected(type, name) && (original is null || original(owner, value));
        }
    }

    private bool Selected(Type type, string name)
    {
        var selection = _httpContextAccessor.HttpContext?.Features.Get<FieldSelection>();
        return selection is null || selection.Resource != type || selection.Names.Contains(name);
    }
}
