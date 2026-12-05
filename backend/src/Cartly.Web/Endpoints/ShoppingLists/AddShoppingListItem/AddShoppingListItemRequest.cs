namespace Cartly.Web.Endpoints.ShoppingLists.AddShoppingListItem;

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

    /// <summary>
    /// The price of one unit of the quantity's unit (per piece, pack, kilogram, liter…), in the
    /// list's currency, as on a receipt; the line total is this times the quantity.
    /// </summary>
    public decimal? UnitPrice { get; set; }
}
