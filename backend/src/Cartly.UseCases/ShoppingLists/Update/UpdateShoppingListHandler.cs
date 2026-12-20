using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Concurrency;

namespace Cartly.UseCases.ShoppingLists.Update;

public class UpdateShoppingListHandler(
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
            return AuthenticationErrors.NotSignedIn;
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(command.Id),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }
        if (!list.IsOwnedBy(userId))
        {
            return ShoppingListErrors.OwnerOnlyUpdate;
        }
        if (!ConcurrencyErrors.Matches(command.ExpectedVersion, list))
        {
            return ConcurrencyErrors.StaleVersion;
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
        return ShoppingListDto.From(list);
    }
}
