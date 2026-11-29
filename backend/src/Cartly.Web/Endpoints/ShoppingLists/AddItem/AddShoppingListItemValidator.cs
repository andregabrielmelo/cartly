using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;

namespace Cartly.Web.Endpoints.ShoppingLists.AddItem;

public sealed class AddShoppingListItemValidator : Validator<AddShoppingListItemRequest>
{
    private static readonly int MaxMinorUnits = Currency.List.Max(currency => currency.MinorUnits);

    public AddShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEqual(Guid.Empty);
        RuleFor(x => x.Name)
            .NotEmpty()
            .Must(text => text is null || !string.IsNullOrWhiteSpace(text))
            .WithMessage("Must not be blank.")
            .MaximumLength(ShoppingListItemName.MaxLength);
        RuleFor(x => x.Note).MaximumLength(ShoppingListItemNote.MaxLength);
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
                    // A unit that isn't sent counts as a piece.
                    var unit = MeasurementUnit.TryFromName(
                        request.Unit?.Trim() ?? string.Empty,
                        ignoreCase: true,
                        out var named
                    )
                        ? named
                        : MeasurementUnit.Piece;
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
