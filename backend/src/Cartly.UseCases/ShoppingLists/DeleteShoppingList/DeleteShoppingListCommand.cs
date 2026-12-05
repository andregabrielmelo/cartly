using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.DeleteShoppingList;

/// <summary>Deletes a list and its items for good. Owner only.</summary>
public record DeleteShoppingListCommand(ShoppingListId Id, int? ExpectedVersion) : ICommand<Result>;
