namespace Cartly.Web.Endpoints.ShoppingLists.UpdateShoppingListItem;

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

    /// <summary>
    /// The price of one unit of the quantity's unit (per piece, pack, kilogram, liter…), in the
    /// list's currency, as on a receipt; the line total is this times the quantity.
    /// </summary>
    public decimal? UnitPrice { get; set; }

    /// <summary>Removes the unit price.</summary>
    public bool ClearUnitPrice { get; set; }

    /// <summary>
    /// True puts the item in the cart, false takes it out. Absolute, so sending it twice changes
    /// nothing.
    /// </summary>
    public bool? Checked { get; set; }
}
