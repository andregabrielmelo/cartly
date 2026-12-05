using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.LeaveShoppingList;

/// <summary>The caller leaves a list shared with them. An owner deletes the list instead.</summary>
public record LeaveShoppingListCommand(ShoppingListId ListId) : ICommand<Result>;
