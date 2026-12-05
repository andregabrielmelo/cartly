namespace Cartly.UseCases.Constants;

public static class PaginationConstants
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;
    public const string PageParameter = "page";
    public const string PageSizeParameter = "per_page";

    /// <summary>The query parameter that orders a collection: <c>sort=name</c>, <c>sort=-name</c>.</summary>
    public const string SortParameter = "sort";

    /// <summary>The query parameter that searches a collection's text columns.</summary>
    public const string SearchParameter = "q";

    /// <summary>The longest search text a collection accepts.</summary>
    public const int MaxSearchLength = 100;
}
