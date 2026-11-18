using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>Builds an item's quantity and price from request values, in the list's currency.</summary>
public static class ShoppingListInput
{
    /// <summary>The quantity, or null when neither part is sent and there's none to keep.</summary>
    public static Result<Quantity?> Quantity(
        decimal? value,
        MeasurementUnit? unit,
        Quantity? current = null
    )
    {
        if (value is null && unit is null)
        {
            return Result<Quantity?>.Success(current);
        }
        var newValue = value ?? current?.Value;
        if (newValue is null)
        {
            return Result<Quantity?>.Invalid(
                new ValidationError("quantity", "A unit needs a quantity.")
            );
        }
        var quantity = Core.ValueObjects.Quantity.Create(
            newValue.Value,
            unit ?? current?.Unit ?? MeasurementUnit.Piece
        );
        return quantity.IsSuccess
            ? quantity.Value
            : Result<Quantity?>.Invalid([.. quantity.ValidationErrors]);
    }

    public static Result<ItemPrice?> Price(decimal? amount, PriceBasis? basis, Currency currency)
    {
        if (amount is null)
        {
            return Result<ItemPrice?>.Success(null);
        }
        var money = Money.Create(amount.Value, currency, "priceAmount");
        return money.IsSuccess
            ? new ItemPrice(money.Value, basis ?? PriceBasis.PerUnit)
            : Result<ItemPrice?>.Invalid([.. money.ValidationErrors]);
    }
}
