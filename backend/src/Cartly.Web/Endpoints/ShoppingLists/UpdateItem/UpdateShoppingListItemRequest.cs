namespace Cartly.Web.Endpoints.ShoppingLists.UpdateItem;

public sealed class UpdateShoppingListItemRequest
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }

    public string? Name { get; set; }

    public string? Note { get; set; }

    public bool ClearNote { get; set; }

    /// <summary>A new quantity; sent alone, it keeps the unit.</summary>
    public decimal? Quantity { get; set; }

    /// <summary>A new unit; sent alone, it keeps the quantity.</summary>
    public string? Unit { get; set; }

    public bool ClearQuantity { get; set; }

    public decimal? PriceAmount { get; set; }

    public string? PriceBasis { get; set; }

    public bool ClearPrice { get; set; }

    /// <summary>
    /// True puts the item in the cart, false takes it out. Absolute, so sending it twice changes
    /// nothing.
    /// </summary>
    public bool? Checked { get; set; }
}
