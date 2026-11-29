using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Errors;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Items.Update;

/// <summary>
/// Turns the request's fields and <c>Clear*</c> flags into <see cref="ShoppingListItemChanges"/>: a flag
/// removes its field (and wins over a value sent with it), a value sets it, and a field not sent
/// stays as it is. A quantity or price sent in parts is merged with the item's current one.
/// <c>Checked</c>, when sent, is applied after the field changes, in the same save.
/// </summary>
public class UpdateShoppingListItemHandler(
    ItemWrite write,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<UpdateShoppingListItemCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        UpdateShoppingListItemCommand command,
        CancellationToken cancellationToken
    ) =>
        write.RunAsync(
            command.ListId,
            list =>
            {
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
                var price = PriceChange(command, current.Price, list.Currency);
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
                    Price = price.Value,
                };
                var updated = list.UpdateItem(command.ItemId, changes);
                if (!updated.IsSuccess || command.Checked is null)
                {
                    return updated;
                }
                return list.SetItemChecked(
                    command.ItemId,
                    command.Checked.Value,
                    currentUser.Id!.Value,
                    time.GetUtcNow()
                );
            },
            cancellationToken
        );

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
        var merged = ShoppingListInput.Quantity(command.Quantity, command.Unit, current.Quantity);
        return merged.IsSuccess ? new Optional<Quantity?>(merged.Value) : merged.Map();
    }

    private static Result<Optional<Price?>> PriceChange(
        UpdateShoppingListItemCommand command,
        Price? current,
        Currency currency
    )
    {
        if (command.ClearPrice)
        {
            return new Optional<Price?>(null);
        }
        if (command.PriceAmount is null && command.PriceBasis is null)
        {
            return default(Optional<Price?>);
        }
        var merged = ShoppingListInput.MergePrice(
            command.PriceAmount,
            command.PriceBasis,
            current,
            currency
        );
        return merged.IsSuccess ? new Optional<Price?>(merged.Value) : merged.Map();
    }
}
