using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.ShoppingLists.Members.ChangeRole;

/// <summary>Makes a member an editor or a viewer. Owner only.</summary>
public record ChangeMemberRoleCommand(ShoppingListId ListId, UserId UserId, ShoppingListRole Role)
    : ICommand<Result<ShoppingListDto>>;
