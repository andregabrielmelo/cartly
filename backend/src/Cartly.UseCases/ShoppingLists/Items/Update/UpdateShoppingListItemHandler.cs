using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists.Items.Update;

/// <summary>
/// Turns the request's fields and <c>Clear*</c> flags into <see cref="ItemChanges"/>: a flag
/// removes its field (and wins over a value sent with it), a value sets it, and a field not sent
/// stays as it is. A quantity or price sent in parts is merged with the item's current one.
/// </summary>
public class UpdateShoppingListItemHandler(ItemWrite write, TimeProvider time)
    : ICommandHandler<UpdateShoppingListItemCommand, Result<ShoppingListDto>>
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
                    return Result.NotFound(ShoppingListErrors.ItemNotFound);
                }

                var quantity = QuantityChange(command, current);
                if (!quantity.IsSuccess)
                {
                    return quantity.WithoutValue();
                }
                var price = PriceChange(command, current.PriceIn(list.Currency), list.Currency);
                if (!price.IsSuccess)
                {
                    return price.WithoutValue();
                }

                var changes = new ItemChanges
                {
                    Name = command.Name is { } name ? name : default(Optional<ItemName>),
                    Category = command.Category is { } category
                        ? category
                        : default(Optional<ItemCategory>),
                    Note = NoteChange(command),
                    Quantity = quantity.Value,
                    Price = price.Value,
                };
                return list.UpdateItem(command.ItemId, changes, time.GetUtcNow()).WithoutValue();
            },
            cancellationToken
        );

    private static Optional<ItemNote?> NoteChange(UpdateShoppingListItemCommand command)
    {
        if (command.ClearNote)
        {
            return new Optional<ItemNote?>(null);
        }
        return command.Note is { } note ? new Optional<ItemNote?>(note) : default;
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
        return merged.IsSuccess
            ? new Optional<Quantity?>(merged.Value)
            : merged.Failed<Optional<Quantity?>>();
    }

    private static Result<Optional<ItemPrice?>> PriceChange(
        UpdateShoppingListItemCommand command,
        ItemPrice? current,
        Currency currency
    )
    {
        if (command.ClearPrice)
        {
            return new Optional<ItemPrice?>(null);
        }
        if (command.PriceAmount is null && command.PriceBasis is null)
        {
            return default(Optional<ItemPrice?>);
        }
        var merged = ShoppingListInput.MergePrice(
            command.PriceAmount,
            command.PriceBasis,
            current,
            currency
        );
        return merged.IsSuccess
            ? new Optional<ItemPrice?>(merged.Value)
            : merged.Failed<Optional<ItemPrice?>>();
    }
}
