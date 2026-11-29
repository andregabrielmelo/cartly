using Cartly.Core.Enumerations;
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
            : Result<Quantity?>.Invalid([.. quantity.ValidationErrors]).ForField("quantity");
    }

    public static Result<Price?> Price(decimal? amount, PriceBasis? basis, Currency currency)
    {
        if (amount is null)
        {
            return Result<Price?>.Success(null);
        }
        var money = Money.Create(amount.Value, currency);
        return money.IsSuccess
            ? new Price(money.Value, basis ?? PriceBasis.PerUnit)
            : Result<Price?>.Invalid([.. money.ValidationErrors]).ForField("priceAmount");
    }

    /// <summary>
    /// A whole new price from the parts sent, merged with <paramref name="current"/>: an amount
    /// sent alone keeps the current basis, and a basis sent alone keeps the current amount
    /// (there must be one). A new basis defaults to <see cref="PriceBasis.PerUnit"/>.
    /// </summary>
    public static Result<Price> MergePrice(
        decimal? amount,
        PriceBasis? basis,
        Price? current,
        Currency currency
    )
    {
        var newAmount = amount ?? current?.Amount.Amount;
        if (newAmount is null)
        {
            return Result<Price>.Invalid(
                new ValidationError("priceAmount", "A price needs an amount.")
            );
        }
        var money = Money.Create(newAmount.Value, currency);
        return money.IsSuccess
            ? new Price(money.Value, basis ?? current?.Basis ?? PriceBasis.PerUnit)
            : Result<Price>.Invalid([.. money.ValidationErrors]).ForField("priceAmount");
    }
}
