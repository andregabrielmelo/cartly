namespace Cartly.Web.Endpoints.ShoppingLists.AddItem;

public sealed class AddShoppingListItemRequest
{
    /// <summary>The list's id, from the route.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Optional: the item's id, a UUID you make (v7 preferred). Sending the same id again
    /// changes nothing, so a retried request never adds a second item.
    /// </summary>
    public Guid? ItemId { get; set; }

    public required string Name { get; set; }

    public string? Note { get; set; }

    public decimal? Quantity { get; set; }

    /// <summary>Piece (default), Pack, Kilogram, Gram, Liter or Milliliter.</summary>
    public string? Unit { get; set; }

    /// <summary>The price, in the list's currency.</summary>
    public decimal? PriceAmount { get; set; }

    /// <summary>PerUnit (default: the price of one unit) or LineTotal (the price of the whole line).</summary>
    public string? PriceBasis { get; set; }
}
