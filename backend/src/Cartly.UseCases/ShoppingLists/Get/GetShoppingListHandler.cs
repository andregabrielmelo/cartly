namespace Cartly.UseCases.ShoppingLists.Get;

public class GetShoppingListHandler(ShoppingListAccess access, ShoppingListDtoBuilder dtos)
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
        return list.IsSuccess
            ? await dtos.BuildAsync(list.Value, cancellationToken)
            : list.Failed<ShoppingListDto>();
    }
}
