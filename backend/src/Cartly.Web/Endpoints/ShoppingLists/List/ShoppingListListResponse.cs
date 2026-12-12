namespace Cartly.Web.Endpoints.ShoppingLists.List;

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
