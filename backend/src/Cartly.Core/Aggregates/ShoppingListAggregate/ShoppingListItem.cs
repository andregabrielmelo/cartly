using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// An item on a <see cref="ShoppingList"/>, changed only through the list, which keeps the rules
/// that depend on the whole list (its currency, how many items it has). The
/// <see cref="Quantity"/> and <see cref="Price"/> are value objects, stored whole (EF Core complex
/// types); the derived <see cref="LineTotal"/> is stored too, so list summaries can add it up in
/// SQL. Items keep the order they were added in (<see cref="Position"/>).
/// </summary>
public class ShoppingListItem : EntityBase<ShoppingListItem, ShoppingListItemId>
{
    // For EF Core.
    private ShoppingListItem() { }

    internal ShoppingListItem(
        ShoppingListItemId id,
        ShoppingListId listId,
        ShoppingListItemName name,
        double position,
        UserId addedBy,
        DateTimeOffset now
    )
    {
        Id = id;
        ShoppingListId = listId;
        Name = name;
        Position = position;
        AddedBy = addedBy;
        AddedAtUtc = now;
    }

    public ShoppingListId ShoppingListId { get; private set; }

    public ShoppingListItemName Name { get; private set; }

    public ShoppingListItemNote? Note { get; private set; }

    public Quantity? Quantity { get; private set; }

    /// <summary>The price, always in the list's currency (the list makes sure of it).</summary>
    public Price? Price { get; private set; }

    /// <summary>The line's total in the list's currency; null without a price.</summary>
    public decimal? LineTotal { get; private set; }

    /// <summary>Whether the item is in the cart.</summary>
    public bool IsChecked { get; private set; }

    /// <summary>Where the item sorts: the order it was added in.</summary>
    public double Position { get; private set; }

    public UserId AddedBy { get; private set; }

    public DateTimeOffset AddedAtUtc { get; private set; }

    public UserId? CheckedBy { get; private set; }

    public DateTimeOffset? CheckedAtUtc { get; private set; }

    internal void Rename(ShoppingListItemName name) => Name = name;

    internal void SetNote(ShoppingListItemNote? note) => Note = note;

    internal void SetQuantityAndPrice(Quantity? quantity, Price? price)
    {
        Quantity = quantity;
        Price = price;
        LineTotal = price?.LineTotal(quantity).Amount;
    }

    /// <summary>Puts the item in the cart or takes it out. Absolute, so repeating it changes nothing.</summary>
    internal void SetChecked(bool isChecked, UserId actor, DateTimeOffset now)
    {
        if (isChecked && !IsChecked)
        {
            CheckedBy = actor;
            CheckedAtUtc = now;
        }
        else if (!isChecked)
        {
            CheckedBy = null;
            CheckedAtUtc = null;
        }
        IsChecked = isChecked;
    }
}
