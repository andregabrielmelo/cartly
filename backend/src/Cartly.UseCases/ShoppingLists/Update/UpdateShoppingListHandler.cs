using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Update;

public class UpdateShoppingListHandler(
    ShoppingListDtoBuilder dtos,
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser
) : ICommandHandler<UpdateShoppingListCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        UpdateShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return Result<ShoppingListDto>.Unauthorized();
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(command.Id),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return Result<ShoppingListDto>.NotFound();
        }
        if (!list.IsOwnedBy(userId))
        {
            return Result<ShoppingListDto>.Forbidden(
                "Only the list's owner can rename it or change its store."
            );
        }
        if (!ConcurrencyResults.Matches(command.ExpectedVersion, list))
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

        await shoppingLists.SaveChangesAsync(cancellationToken);
        return await dtos.BuildAsync(list, cancellationToken);
    }
}
