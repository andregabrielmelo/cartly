using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Get;

public class GetShoppingListHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    ShoppingListDtoBuilder dtos
) : IQueryHandler<GetShoppingListQuery, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        GetShoppingListQuery request,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return Result<ShoppingListDto>.Unauthorized();
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(request.Id),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return Result<ShoppingListDto>.NotFound();
        }
        return await dtos.BuildAsync(list, cancellationToken);
    }
}
