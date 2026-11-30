using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Errors;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Items.Update;

/// <summary>
/// Turns the request's fields and <c>Clear*</c> flags into <see cref="ShoppingListItemChanges"/>: a flag
/// removes its field (and wins over a value sent with it), a value sets it, and a field not sent
/// stays as it is. A quantity sent in parts is merged with the item's current one.
/// <c>Checked</c>, when sent, is applied after the field changes, in the same save.
/// </summary>
public class UpdateShoppingListItemHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<UpdateShoppingListItemCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        UpdateShoppingListItemCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return Result<ShoppingListDto>.Unauthorized();
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(command.ListId),
            cancellationToken
        );
        // Anyone on the list may change its items; someone not on it never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return Result<ShoppingListDto>.NotFound();
        }

        var current = list.Items.FirstOrDefault(item => item.Id == command.ItemId);
        if (current is null)
        {
            return ShoppingListErrors.ItemNotFound;
        }

        var quantity = QuantityChange(command, current);
        if (!quantity.IsSuccess)
        {
            return quantity.Map();
        }
        var price = UnitPriceChange(command, list.Currency);
        if (!price.IsSuccess)
        {
            return price.Map();
        }

        var changes = new ShoppingListItemChanges
        {
            Name = command.Name is not null
                ? command.Name.Value
                : default(Optional<ShoppingListItemName>),
            Note = NoteChange(command),
            Quantity = quantity.Value,
            UnitPrice = price.Value,
        };
        var updated = list.UpdateItem(command.ItemId, changes);
        if (!updated.IsSuccess)
        {
            return updated;
        }
        if (command.Checked is not null)
        {
            var checkedResult = list.SetItemChecked(
                command.ItemId,
                command.Checked.Value,
                userId.Value,
                time.GetUtcNow()
            );
            if (!checkedResult.IsSuccess)
            {
                return checkedResult;
            }
        }

        // A save that loses a race to another write throws ConcurrencyConflictException (409).
        await shoppingLists.SaveChangesAsync(cancellationToken);
        return ShoppingListDto.From(list);
    }

    private static Optional<ShoppingListItemNote?> NoteChange(UpdateShoppingListItemCommand command)
    {
        if (command.ClearNote)
        {
            return new Optional<ShoppingListItemNote?>(null);
        }
        return command.Note is not null
            ? new Optional<ShoppingListItemNote?>(command.Note.Value)
            : default;
    }

    private static Result<Optional<Quantity?>> QuantityChange(
        UpdateShoppingListItemCommand command,
        ShoppingListItem current
    )
    {
        if (command.ClearQuantity)
        {
            return new Optional<Quantity?>(null);
        }
        if (command.Quantity is null && command.Unit is null)
        {
            return default(Optional<Quantity?>);
        }
        // A part not sent is kept from the item's quantity (a piece when it had none).
        var value = command.Quantity ?? current.Quantity?.Value;
        if (value is null)
        {
            return Result<Optional<Quantity?>>.Invalid(
                new ValidationError("quantity", "A unit needs a quantity.")
            );
        }
        var merged = Quantity
            .Create(value.Value, command.Unit ?? current.Quantity?.Unit ?? MeasurementUnit.Piece)
            .ForField("quantity");
        return merged.IsSuccess ? new Optional<Quantity?>(merged.Value) : merged.Map();
    }

    private static Result<Optional<Money?>> UnitPriceChange(
        UpdateShoppingListItemCommand command,
        Currency currency
    )
    {
        if (command.ClearUnitPrice)
        {
            return new Optional<Money?>(null);
        }
        if (command.UnitPrice is null)
        {
            return default(Optional<Money?>);
        }
        // Always in the list's currency.
        var unitPrice = Money.Create(command.UnitPrice.Value, currency).ForField("unitPrice");
        return unitPrice.IsSuccess ? new Optional<Money?>(unitPrice.Value) : unitPrice.Map();
    }
}
