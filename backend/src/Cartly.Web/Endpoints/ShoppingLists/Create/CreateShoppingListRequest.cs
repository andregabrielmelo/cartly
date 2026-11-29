namespace Cartly.Web.Endpoints.ShoppingLists.Create;

public sealed class CreateShoppingListRequest
{
    public required string Name { get; set; }

    /// <summary>Where you'll shop, as plain text.</summary>
    public string? Store { get; set; }
}
