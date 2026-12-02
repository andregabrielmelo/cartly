using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Errors;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Aggregates.UserAggregate.Specifications;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Get;

public class GetShoppingListHandler(
    IRepository<ShoppingList> shoppingLists,
    IRepository<User> users,
    ICurrentUser currentUser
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
            return ShoppingListErrors.NotFound;
        }

        // Reading the list names its owner and members (writes leave the names out).
        var profiles = await users.ListAsync(
            new UsersByIdsSpecification([
                list.OwnerId,
                .. list.Members.Select(member => member.UserId),
            ]),
            cancellationToken
        );

        return ShoppingListDto.From(
            list,
            profiles.Where(profile => profile.Id == list.OwnerId).FirstOrDefault(),
            profiles.Where(profile => list.Members.Any(m => m.UserId == profile.Id))
        );
    }
}
