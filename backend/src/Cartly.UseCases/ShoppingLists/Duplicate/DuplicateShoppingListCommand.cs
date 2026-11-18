using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Duplicate;

/// <summary>"Shop this again": a new active list for the caller with every item to buy.</summary>
public record DuplicateShoppingListCommand(ShoppingListId Id) : ICommand<Result<ShoppingListDto>>;
