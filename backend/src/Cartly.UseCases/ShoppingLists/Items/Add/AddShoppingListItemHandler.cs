using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Items.Add;

public class AddShoppingListItemHandler(
    ItemWrite write,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<AddShoppingListItemCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        AddShoppingListItemCommand command,
        CancellationToken cancellationToken
    )
    {
        var itemId = command.ItemId ?? ShoppingListItemId.New();
        return write.RunAsync(
            command.ListId,
            list =>
            {
                var quantity = ShoppingListInput.Quantity(command.Quantity, command.Unit);
                if (!quantity.IsSuccess)
                {
                    return quantity.WithoutValue();
                }
                var price = ShoppingListInput.Price(
                    command.PriceAmount,
                    command.PriceBasis,
                    list.Currency
                );
                if (!price.IsSuccess)
                {
                    return price.WithoutValue();
                }
                return list.AddItem(
                        itemId,
                        command.Name,
                        command.Category ?? ShoppingListItemCategory.Other,
                        command.Note,
                        quantity.Value,
                        price.Value,
                        currentUser.Id!.Value,
                        time.GetUtcNow()
                    )
                    .WithoutValue();
            },
            cancellationToken
        );
    }
}
