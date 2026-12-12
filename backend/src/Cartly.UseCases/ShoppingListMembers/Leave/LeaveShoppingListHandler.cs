using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListMembers.Leave;

public class LeaveShoppingListHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser
) : ICommandHandler<LeaveShoppingListCommand, Result>
{
    public async ValueTask<Result> Handle(
        LeaveShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return AuthenticationErrors.NotSignedIn;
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
        // The owner leaving throws OwnerCannotLeaveException (409).
        list.RemoveMember(userId.Value);
        // A save that loses a race to another write throws ConcurrencyConflictException (409).
        await shoppingLists.SaveChangesAsync(cancellationToken);
        return Success.Instance;
    }
}
