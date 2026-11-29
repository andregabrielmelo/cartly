using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Delete;

/// <summary>Deletes a list and its items for good. Owner only.</summary>
public record DeleteShoppingListCommand(ShoppingListId Id, uint? ExpectedVersion)
    : ICommand<Result>;
