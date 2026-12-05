using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.GetShoppingList;

/// <summary>A list with its items. Not cached: whether the caller may see it is checked every time.</summary>
public record GetShoppingListQuery(ShoppingListId Id) : IQuery<Result<ShoppingListDto>>;
