using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.ShoppingLists.Members.Remove;

/// <summary>
/// Takes someone off the list: they lose access at once, history included. Items they added
/// stay, shown as a former member's. Owner only.
/// </summary>
public record RemoveMemberCommand(ShoppingListId ListId, UserId UserId)
    : ICommand<Result<ShoppingListDto>>;
