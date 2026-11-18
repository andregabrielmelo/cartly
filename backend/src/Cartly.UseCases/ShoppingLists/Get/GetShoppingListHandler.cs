namespace Cartly.UseCases.ShoppingLists.Get;

public class GetShoppingListHandler(ShoppingListAccess access)
    : IQueryHandler<GetShoppingListQuery, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        GetShoppingListQuery request,
        CancellationToken cancellationToken
    )
    {
        var list = await access.LoadAsync(
            request.Id,
            ShoppingListAction.Read,
            cancellationToken,
            readOnly: true
        );
        return list.Map(ShoppingListDto.From);
    }
}
