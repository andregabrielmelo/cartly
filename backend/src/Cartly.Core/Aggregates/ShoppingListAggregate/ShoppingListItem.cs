using System.Globalization;
using System.Text;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// An item on a <see cref="ShoppingList"/>, changed only through the list, which keeps the
/// rules that depend on the whole list (its status, its currency, the order of its items). The
/// quantity and price are stored as their parts, and the derived <see cref="LineTotal"/> and
/// <see cref="PricePerBaseUnit"/> as columns, so later reports can use plain SQL.
/// </summary>
public class ShoppingListItem : EntityBase<ShoppingListItem, ShoppingListItemId>
{
    // For EF Core.
    private ShoppingListItem() { }

    internal ShoppingListItem(
        ShoppingListItemId id,
        ShoppingListId listId,
        ItemName name,
        ItemCategory category,
        double position,
        UserId addedBy,
        DateTimeOffset now
    )
    {
        Id = id;
        ShoppingListId = listId;
        Rename(name);
        Category = category;
        State = ItemState.ToBuy;
        Position = position;
        AddedBy = addedBy;
        AddedAtUtc = now;
    }

    public ShoppingListId ShoppingListId { get; private set; }

    public ItemName Name { get; private set; }

    /// <summary>The name lowercased, without accents and with single spaces, for matching items.</summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public ItemCategory Category { get; private set; } = ItemCategory.Other;

    public ItemNote? Note { get; private set; }

    public decimal? QuantityValue { get; private set; }

    public MeasurementUnit? QuantityUnit { get; private set; }

    /// <summary>The price's amount, in the list's currency.</summary>
    public decimal? PriceAmount { get; private set; }

    public PriceBasis? PriceBasis { get; private set; }

    /// <summary>The line's total in the list's currency; null without a price.</summary>
    public decimal? LineTotal { get; private set; }

    /// <summary>The price per piece, kilogram or liter; null without a price or a quantity.</summary>
    public decimal? PricePerBaseUnit { get; private set; }

    public ItemState State { get; private set; } = ItemState.ToBuy;

    /// <summary>The item's place in the list: items sort by it, and a move takes the midpoint of its new neighbors.</summary>
    public double Position { get; private set; }

    public UserId AddedBy { get; private set; }

    public DateTimeOffset AddedAtUtc { get; private set; }

    public UserId? CheckedBy { get; private set; }

    public DateTimeOffset? CheckedAtUtc { get; private set; }

    public Quantity? Quantity =>
        QuantityValue is { } value && QuantityUnit is { } unit
            ? Quantity.Create(value, unit).Value
            : null;

    public bool HasPrice => PriceAmount is not null;

    public ItemPrice? PriceIn(Currency currency) =>
        PriceAmount is { } amount && PriceBasis is { } basis
            ? new ItemPrice(Money.Rounded(amount, currency), basis)
            : null;

    public static string Normalize(string name)
    {
        var decomposed = name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }
            if (char.IsWhiteSpace(character))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                }
                lastWasSpace = true;
                continue;
            }
            builder.Append(character);
            lastWasSpace = false;
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    internal void Rename(ItemName name)
    {
        Name = name;
        NormalizedName = Normalize(name.Value);
    }

    internal void Categorize(ItemCategory category) => Category = category;

    internal void SetNote(ItemNote? note) => Note = note;

    internal void SetQuantityAndPrice(Quantity? quantity, ItemPrice? price)
    {
        QuantityValue = quantity?.Value;
        QuantityUnit = quantity?.Unit;
        PriceAmount = price?.Amount.Amount;
        PriceBasis = price?.Basis;
        LineTotal = price?.LineTotal(quantity).Amount;
        PricePerBaseUnit = price?.PricePerBaseUnit(quantity);
    }

    internal void SetState(ItemState state, UserId actor, DateTimeOffset now)
    {
        if (state.IsChecked && !State.IsChecked)
        {
            CheckedBy = actor;
            CheckedAtUtc = now;
        }
        else if (!state.IsChecked)
        {
            CheckedBy = null;
            CheckedAtUtc = null;
        }
        State = state;
    }

    internal void MoveTo(double position) => Position = position;

    /// <summary>A fresh, unchecked copy for another list, as when shopping a list again.</summary>
    internal ShoppingListItem CopyTo(
        ShoppingListId listId,
        Currency currency,
        UserId addedBy,
        DateTimeOffset now
    )
    {
        var copy = new ShoppingListItem(
            ShoppingListItemId.New(),
            listId,
            Name,
            Category,
            Position,
            addedBy,
            now
        );
        copy.SetNote(Note);
        copy.SetQuantityAndPrice(Quantity, PriceIn(currency));
        return copy;
    }
}
