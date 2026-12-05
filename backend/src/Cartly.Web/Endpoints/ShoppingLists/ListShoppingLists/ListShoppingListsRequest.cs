using Cartly.UseCases.Constants;

namespace Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;

public sealed class ListShoppingListsRequest
{
    [BindFrom("page")]
    public int Page { get; init; } = 1;

    [BindFrom("per_page")]
    public int PerPage { get; init; } = PaginationConstants.DefaultPageSize;
}
