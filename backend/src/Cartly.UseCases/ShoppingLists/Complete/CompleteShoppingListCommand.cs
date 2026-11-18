using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Complete;

/// <summary>
/// Finishes the trip on <paramref name="ShoppedOn"/>, the shopper's local date. With
/// <paramref name="CarryOver"/>, the items not bought go to a new active list.
/// </summary>
public record CompleteShoppingListCommand(
    ShoppingListId Id,
    uint? ExpectedVersion,
    DateOnly ShoppedOn,
    bool CarryOver
) : ICommand<Result<CompleteShoppingListResult>>;

/// <param name="CarryOverListId">The new list with the items not bought, when there is one.</param>
public sealed record CompleteShoppingListResult(
    ShoppingListDto List,
    ShoppingListId? CarryOverListId
);
