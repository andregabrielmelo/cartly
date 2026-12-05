namespace Cartly.Web.Endpoints.ShoppingLists.DeleteShoppingList;

public sealed class DeleteShoppingListRequest
{
    public Guid Id { get; set; }

    /// <summary>The ETag you loaded the list with. When sent and stale, nothing is deleted (412).</summary>
    [FromHeader("If-Match", isRequired: false)]
    public string? IfMatch { get; set; }
}
