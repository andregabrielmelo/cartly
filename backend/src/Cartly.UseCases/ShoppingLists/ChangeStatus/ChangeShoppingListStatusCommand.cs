using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.ChangeStatus;

/// <summary>Reopens, archives or restores a list. Owner only.</summary>
public record ChangeShoppingListStatusCommand(
    ShoppingListId Id,
    uint? ExpectedVersion,
    ShoppingListTransition Transition
) : ICommand<Result<ShoppingListDto>>;
