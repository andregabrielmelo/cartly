using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.List;

public class ListShoppingListsHandler(
    IListShoppingListsQueryService query,
    ICurrentUser currentUser
) : IQueryHandler<ListShoppingListsQuery, Result<PagedResult<ShoppingListSummaryDto>>>
{
    public async ValueTask<Result<PagedResult<ShoppingListSummaryDto>>> Handle(
        ListShoppingListsQuery request,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return Result<PagedResult<ShoppingListSummaryDto>>.Unauthorized();
        }
        var userId = currentUser.Id.Value;
        return await query.ListAsync(
            userId,
            request.Status,
            request.Ownership,
            request.EffectivePage,
            request.EffectivePerPage,
            cancellationToken
        );
    }
}
