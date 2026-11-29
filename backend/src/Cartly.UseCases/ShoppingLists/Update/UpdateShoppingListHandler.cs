using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;

namespace Cartly.UseCases.ShoppingLists.Update;

public class UpdateShoppingListHandler(
    ShoppingListDtoBuilder dtos,
    ShoppingListAccess access,
    IRepository<ShoppingList> repository
) : ICommandHandler<UpdateShoppingListCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        UpdateShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var loaded = await access.LoadAsync(
            command.Id,
            ShoppingListAction.Manage,
            cancellationToken
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Map();
        }
        var list = loaded.Value;
        if (!ConcurrencyResults.Matches(command.ExpectedVersion, list.Version))
        {
            return ConcurrencyResults.StaleVersion<ShoppingListDto>();
        }

        if (command.Name is not null)
        {
            list.Rename(command.Name.Value);
        }
        if (command.ClearStore || command.Store is not null)
        {
            list.SetStore(command.ClearStore ? null : command.Store);
        }

        await repository.SaveChangesAsync(cancellationToken);
        return await dtos.BuildAsync(list, cancellationToken);
    }
}
