namespace Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;

public record ShoppingListListResponse : UseCases.PagedResult<ShoppingListSummaryRecord>
{
    public ShoppingListListResponse(
        IReadOnlyList<ShoppingListSummaryRecord> items,
        int page,
        int perPage,
        int totalCount,
        int totalPages
    )
        : base(items, page, perPage, totalCount, totalPages) { }
}
