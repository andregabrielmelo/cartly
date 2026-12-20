using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Guests.Create;

/// <summary>
/// The two lists a guest starts with, built through the aggregate's own methods so they follow
/// its rules: one the guest owns and shares with their friend, part of it already in the cart,
/// and one the friend owns and shares with the guest. Between them they show what Cartly does:
/// quantities in every kind of unit, unit prices and line totals, an unpriced item, notes, the
/// list and cart totals, and sharing both ways.
/// </summary>
public static class GuestSampleLists
{
    public static IReadOnlyList<ShoppingList> For(UserId guest, UserId friend, DateTimeOffset now)
    {
        var groceries = ShoppingList.Create(
            guest,
            ShoppingListName.From("Weekly groceries"),
            Currency.BRL,
            StoreName.From("Green Valley Market")
        );
        Add(groceries, guest, now, "Eggs", "Free-range", 12, MeasurementUnit.Piece, 0.95m);
        Add(
            groceries,
            guest,
            now,
            "Coffee beans",
            "Medium roast, 500 g",
            1,
            MeasurementUnit.Pack,
            39.90m
        );
        Add(groceries, friend, now, "Olive oil", null, 0.5m, MeasurementUnit.Liter, 79.80m);
        Add(groceries, guest, now, "Parmesan", null, 200, MeasurementUnit.Gram, 0.12m);
        Add(groceries, friend, now, "Basil", "If it looks fresh", null, null, null);
        Add(
            groceries,
            guest,
            now,
            "Bananas",
            null,
            1.2m,
            MeasurementUnit.Kilogram,
            6.99m,
            checkedBy: friend
        );
        Add(
            groceries,
            guest,
            now,
            "Whole milk",
            null,
            2,
            MeasurementUnit.Liter,
            5.49m,
            checkedBy: guest
        );
        Add(
            groceries,
            friend,
            now,
            "Sourdough bread",
            null,
            1,
            MeasurementUnit.Piece,
            14.90m,
            checkedBy: friend
        );
        Add(
            groceries,
            guest,
            now,
            "Tomatoes",
            null,
            0.8m,
            MeasurementUnit.Kilogram,
            8.49m,
            checkedBy: friend
        );
        groceries.AddMember(friend, now);

        var barbecue = ShoppingList.Create(
            friend,
            ShoppingListName.From("Saturday barbecue"),
            Currency.BRL,
            StoreName.From("Corner Butcher")
        );
        Add(
            barbecue,
            friend,
            now,
            "Picanha",
            "Ask for the fat cap on",
            1.5m,
            MeasurementUnit.Kilogram,
            89.90m
        );
        Add(barbecue, friend, now, "Sausages", null, 1, MeasurementUnit.Kilogram, 32.90m);
        Add(barbecue, guest, now, "Charcoal", null, 2, MeasurementUnit.Pack, 24.90m);
        Add(barbecue, guest, now, "Garlic bread", null, 2, MeasurementUnit.Pack, 12.50m);
        Add(barbecue, friend, now, "Lemonade", null, 3, MeasurementUnit.Liter, 6.00m);
        Add(barbecue, guest, now, "Ice", null, 2, MeasurementUnit.Pack, 8.00m, checkedBy: guest);
        Add(barbecue, friend, now, "Napkins", null, null, null, null);
        barbecue.AddMember(guest, now);

        return [groceries, barbecue];
    }

    private static void Add(
        ShoppingList list,
        UserId addedBy,
        DateTimeOffset now,
        string name,
        string? note,
        decimal? quantity,
        MeasurementUnit? unit,
        decimal? unitPrice,
        UserId? checkedBy = null
    )
    {
        var id = ShoppingListItemId.New();
        list.AddItem(
            id,
            ShoppingListItemName.From(name),
            note is null ? null : ShoppingListItemNote.From(note),
            quantity is null || unit is null ? null : Quantity.Create(quantity.Value, unit),
            unitPrice is null ? null : Money.Create(unitPrice.Value, list.Currency),
            addedBy,
            now
        );
        if (checkedBy is not null)
        {
            list.SetItemChecked(id, true, checkedBy.Value, now);
        }
    }
}
