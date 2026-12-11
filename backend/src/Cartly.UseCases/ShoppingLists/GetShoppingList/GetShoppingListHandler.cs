using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Aggregates.UserAggregate.Specifications;

namespace Cartly.UseCases.ShoppingLists.GetShoppingList;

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

        // Only the users the client expanded are loaded (writes leave them out too).
        var userIds = new List<UserId>();
        if (request.Expand.HasFlag(ShoppingListExpansions.Owner))
        {
            userIds.Add(list.OwnerId);
        }
        if (request.Expand.HasFlag(ShoppingListExpansions.Members))
        {
            userIds.AddRange(list.Members.Select(member => member.UserId));
        }
        if (userIds.Count == 0)
        {
            return ShoppingListDto.From(list);
        }

        var profiles = await users.ListAsync(
            new UsersByIdsSpecification(userIds),
            cancellationToken
        );

        return ShoppingListDto.From(
            list,
            profiles.FirstOrDefault(profile =>
                request.Expand.HasFlag(ShoppingListExpansions.Owner) && profile.Id == list.OwnerId
            ),
            request.Expand.HasFlag(ShoppingListExpansions.Members)
                ? profiles.Where(profile => list.Members.Any(m => m.UserId == profile.Id))
                : null
        );
    }
}
