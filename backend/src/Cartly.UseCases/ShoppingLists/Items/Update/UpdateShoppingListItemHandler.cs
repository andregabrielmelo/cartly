using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Items.Update;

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
                var quantity = ShoppingListInput.Quantity(
                    command.Quantity,
                    command.Unit,
                    current.Quantity
                );
                if (!quantity.IsSuccess)
                {
                    return quantity.WithoutValue();
                }
                var changes = new ItemChanges
                {
                    Name = command.Name,
                    Category = command.Category,
                    Note = command.Note,
                    ClearNote = command.ClearNote,
                    Quantity = quantity.Value,
                    ClearQuantity = command.ClearQuantity,
                    PriceAmount = command.PriceAmount,
                    PriceBasis = command.PriceBasis,
                    ClearPrice = command.ClearPrice,
                };
                return list.UpdateItem(command.ItemId, changes, time.GetUtcNow()).WithoutValue();
            },
            cancellationToken
        );
}
