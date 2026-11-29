using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>Builds an item's quantity and unit price from request values, in the list's currency.</summary>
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

    /// <summary>
    /// A unit price in the list's currency, or null when none is sent. Too many decimals for the
    /// currency is invalid on <c>unitPrice</c>.
    /// </summary>
    public static Result<Money?> UnitPrice(decimal? amount, Currency currency)
    {
        if (amount is null)
        {
            return Result<Money?>.Success(null);
        }
        var money = Money.Create(amount.Value, currency);
        return money.IsSuccess
            ? money.Value
            : Result<Money?>.Invalid([.. money.ValidationErrors]).ForField("unitPrice");
    }
}
