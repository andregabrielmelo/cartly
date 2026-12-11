using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListMembers.Remove;

/// <summary>
/// Takes someone off the list: they lose access at once, history included. Items they added
/// stay, shown as a former member's. Owner only.
/// </summary>
public record RemoveMemberCommand(ShoppingListId ListId, UserId UserId)
    : ICommand<Result<ShoppingListDto>>;
