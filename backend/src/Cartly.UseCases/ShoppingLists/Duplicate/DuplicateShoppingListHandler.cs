using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Duplicate;

public class DuplicateShoppingListHandler(
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<DuplicateShoppingListCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        DuplicateShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var loaded = await access.LoadAsync(
            command.Id,
            ShoppingListAction.Read,
            cancellationToken,
            readOnly: true
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Map(ShoppingListDto.From);
        }
        var copy = loaded.Value.Duplicate(currentUser.Id!.Value, time.GetUtcNow());
        await repository.AddAsync(copy, cancellationToken);
        return ShoppingListDto.From(copy);
    }
}
