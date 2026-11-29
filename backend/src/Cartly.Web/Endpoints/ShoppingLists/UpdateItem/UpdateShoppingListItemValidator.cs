using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;

namespace Cartly.Web.Endpoints.ShoppingLists.UpdateItem;

public sealed class UpdateShoppingListItemValidator : Validator<UpdateShoppingListItemRequest>
{
    private static readonly int MaxMinorUnits = Currency.List.Max(currency => currency.MinorUnits);

    public UpdateShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Name)
            .Must(text => text is null || !string.IsNullOrWhiteSpace(text))
            .WithMessage("Must not be blank.")
            .MaximumLength(ShoppingListItemName.MaxLength);
        RuleFor(x => x.Note).MaximumLength(ShoppingListItemNote.MaxLength);
        // Without a unit, the item keeps its own, which only the use case knows.
        RuleFor(x => x.Quantity)
            .GreaterThan(0)
            .LessThan(1_000_000_000m)
            .PrecisionScale(12, Core.ValueObjects.Quantity.MaxDecimals, ignoreTrailingZeros: true)
            .WithMessage(
                $"Must have at most {Core.ValueObjects.Quantity.MaxDecimals} decimal places."
            )
            .Must(
                (request, quantity) =>
                {
                    if (quantity is null)
                    {
                        return true;
                    }
                    // Without a unit, the item keeps its own, which only the use case knows.
                    var unit = MeasurementUnit.TryFromName(
                        request.Unit?.Trim() ?? string.Empty,
                        ignoreCase: true,
                        out var named
                    )
                        ? named
                        : null;
                    return unit is null
                        || unit.AllowsFraction
                        || decimal.Truncate(quantity.Value) == quantity;
                }
            )
            .WithMessage("Must be a whole number for pieces and packs.");
        RuleFor(x => x.Unit)
            .Must(name =>
                string.IsNullOrWhiteSpace(name)
                || MeasurementUnit.TryFromName(name, ignoreCase: true, out _)
            )
            .WithMessage(
                $"Must be one of: {string.Join(", ", MeasurementUnit.List.Select(value => value.Name))}."
            );
        // The most decimals any supported currency has (ISO 4217 minor units); the list's own
        // currency may allow fewer, which the domain checks (Money.Create).
        RuleFor(x => x.UnitPrice)
            .GreaterThanOrEqualTo(0)
            .LessThan(10_000_000_000m)
            .PrecisionScale(12, MaxMinorUnits, ignoreTrailingZeros: true)
            .WithMessage($"Must have at most {MaxMinorUnits} decimal places.");
    }
}
