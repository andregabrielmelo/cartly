using Cartly.UseCases.Constants;
using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;

public sealed class ListShoppingListsRequest
{
    [BindFrom("page")]
    public int Page { get; init; } = 1;

    [BindFrom("per_page")]
    public int PerPage { get; init; } = PaginationConstants.DefaultPageSize;

    /// <summary>The order: a field name, or the name with a leading minus for descending.</summary>
    [BindFrom(PaginationConstants.SortParameter)]
    public string? Sort { get; init; }

    /// <summary>Text to search for, ignoring case and accents.</summary>
    [BindFrom(PaginationConstants.SearchParameter)]
    public string? Q { get; init; }

    /// <summary>The properties to return, comma-separated; every property when empty.</summary>
    [BindFrom(ResponseShapingParameters.Fields)]
    public string? Fields { get; init; }
}
