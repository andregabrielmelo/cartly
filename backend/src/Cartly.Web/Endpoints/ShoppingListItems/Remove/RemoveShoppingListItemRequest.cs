namespace Cartly.Web.Endpoints.ShoppingListItems.Remove;

public sealed class RemoveShoppingListItemRequest
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }
}
