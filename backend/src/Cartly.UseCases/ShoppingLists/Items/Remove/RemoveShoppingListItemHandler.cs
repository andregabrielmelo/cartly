namespace Cartly.UseCases.ShoppingLists.Items.Remove;

public class RemoveShoppingListItemHandler(ItemWrite write)
    : ICommandHandler<RemoveShoppingListItemCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        RemoveShoppingListItemCommand command,
        CancellationToken cancellationToken
    ) =>
        write.RunAsync(
            command.ListId,
            list =>
            {
                list.RemoveItem(command.ItemId);
                return Result.Success();
            },
            cancellationToken
        );
}
