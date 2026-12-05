namespace Cartly.Web.Endpoints.ShoppingLists.UpdateShoppingList;

public sealed class UpdateShoppingListRequest
{
    public Guid Id { get; set; }

    /// <summary>The ETag you loaded the list with. When sent and stale, nothing changes (412).</summary>
    [FromHeader("If-Match", isRequired: false)]
    public string? IfMatch { get; set; }

    public string? Name { get; set; }

    public string? Store { get; set; }

    /// <summary>Removes the store.</summary>
    public bool ClearStore { get; set; }
}
