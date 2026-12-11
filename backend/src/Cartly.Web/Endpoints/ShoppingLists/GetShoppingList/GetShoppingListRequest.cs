using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.ShoppingLists.GetShoppingList;

public sealed class GetShoppingListRequest
{
    public Guid Id { get; set; }

    /// <summary>The properties to return, comma-separated; every property when empty.</summary>
    [BindFrom(ResponseShapingParameters.Fields)]
    public string? Fields { get; init; }

    /// <summary>The related users to fill in, comma-separated: owner, members.</summary>
    [BindFrom(ResponseShapingParameters.Expand)]
    public string? Expand { get; init; }
}
