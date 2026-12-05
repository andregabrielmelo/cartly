namespace Cartly.Web.Endpoints.ShoppingLists.CreateShoppingList;

public sealed class CreateShoppingListRequest
{
    public required string Name { get; set; }

    /// <summary>Where you'll shop, as plain text.</summary>
    public string? Store { get; set; }

    /// <summary>
    /// The currency of every price on the list, fixed once it's created: an ISO 4217 code Cartly
    /// supports (BRL, USD or EUR).
    /// </summary>
    public required string Currency { get; set; }
}
