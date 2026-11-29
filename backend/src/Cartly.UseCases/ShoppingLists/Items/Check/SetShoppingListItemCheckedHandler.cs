using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Items.Check;

public class SetShoppingListItemCheckedHandler(
    ItemWrite write,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<SetShoppingListItemCheckedCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        SetShoppingListItemCheckedCommand command,
        CancellationToken cancellationToken
    ) =>
        write.RunAsync(
            command.ListId,
            list =>
                list.SetItemChecked(
                        command.ItemId,
                        command.IsChecked,
                        currentUser.Id!.Value,
                        time.GetUtcNow()
                    )
                    .WithoutValue(),
            cancellationToken
        );
}
