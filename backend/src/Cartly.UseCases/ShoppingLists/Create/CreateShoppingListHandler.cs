using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Create;

public class CreateShoppingListHandler(
    ShoppingListDtoBuilder dtos,
    IRepository<ShoppingList> repository,
    ICurrentUser currentUser
) : ICommandHandler<CreateShoppingListCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        CreateShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return Result<ShoppingListDto>.Unauthorized();
        }
        var ownerId = currentUser.Id.Value;
        var list = ShoppingList.Create(ownerId, command.Name, command.Currency, command.Store);
        await repository.AddAsync(list, cancellationToken);
        return await dtos.BuildAsync(list, cancellationToken);
    }
}
