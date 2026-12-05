namespace Cartly.UseCases.ShoppingLists.ListShoppingLists;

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
            request.EffectivePage,
            request.EffectivePerPage,
            request.EffectiveSort,
            request.EffectiveSearch,
            cancellationToken
        );
    }
}
