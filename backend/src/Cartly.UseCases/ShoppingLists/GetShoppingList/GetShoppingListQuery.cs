using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.GetShoppingList;

/// <summary>
/// A list with its items, and the users <paramref name="Expand"/> asks for. Not cached: whether
/// the caller may see it is checked every time.
/// </summary>
public record GetShoppingListQuery(
    ShoppingListId Id,
    ShoppingListExpansions Expand = ShoppingListExpansions.None
) : IQuery<Result<ShoppingListDto>>;
