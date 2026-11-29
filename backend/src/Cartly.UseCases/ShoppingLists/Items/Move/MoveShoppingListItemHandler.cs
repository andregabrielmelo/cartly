namespace Cartly.UseCases.ShoppingLists.Items.Move;

public class MoveShoppingListItemHandler(ItemWrite write, TimeProvider time)
    : ICommandHandler<MoveShoppingListItemCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        MoveShoppingListItemCommand command,
        CancellationToken cancellationToken
    ) =>
        write.RunAsync(
            command.ListId,
            list => list.MoveItem(command.ItemId, command.AfterItemId, time.GetUtcNow()),
            cancellationToken
        );
}
