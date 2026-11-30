namespace Cartly.Web.Endpoints.ShoppingLists.Items.Remove;

public sealed class RemoveShoppingListItemRequest
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }
}
