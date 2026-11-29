namespace Cartly.Web.Endpoints.ShoppingLists.RemoveItem;

public sealed class RemoveShoppingListItemRequest
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }
}
