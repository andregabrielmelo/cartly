using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListMembers.Remove;

public class RemoveMemberHandler(IRepository<ShoppingList> shoppingLists, ICurrentUser currentUser)
    : ICommandHandler<RemoveMemberCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        RemoveMemberCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return Result<ShoppingListDto>.Unauthorized();
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(command.ListId),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }
        if (!list.IsOwnedBy(userId))
        {
            return Result<ShoppingListDto>.Forbidden("Only the list's owner can remove people.");
        }
        // Removing the owner throws OwnerCannotLeaveException (409).
        list.RemoveMember(command.UserId);
        // A save that loses a race to another write throws ConcurrencyConflictException (409).
        await shoppingLists.SaveChangesAsync(cancellationToken);
        return ShoppingListDto.From(list);
    }
}
