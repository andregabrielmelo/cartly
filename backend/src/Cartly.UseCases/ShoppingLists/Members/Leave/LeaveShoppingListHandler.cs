using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Members.Leave;

public class LeaveShoppingListHandler(
    IRepository<ShoppingList> shoppingLists,
    IPersistenceSession session,
    ICurrentUser currentUser
) : ICommandHandler<LeaveShoppingListCommand, Result>
{
    public async ValueTask<Result> Handle(
        LeaveShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await ConcurrencyRetry.RunAsync<bool>(
            session,
            async ct =>
            {
                var userId = currentUser.Id;
                if (userId is null)
                {
                    return Result<bool>.Unauthorized();
                }
                var list = await shoppingLists.FirstOrDefaultAsync(
                    new ShoppingListByIdSpecification(command.ListId),
                    ct
                );
                // Someone not on the list never learns it exists.
                if (list is null || list.RoleOf(userId) is null)
                {
                    return Result<bool>.NotFound();
                }
                var left = list.RemoveMember(userId.Value);
                if (!left.IsSuccess)
                {
                    return left;
                }
                await shoppingLists.SaveChangesAsync(ct);
                return true;
            },
            cancellationToken
        );
        return result.Map();
    }
}
