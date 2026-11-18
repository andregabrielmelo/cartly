using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Members.Leave;

public class LeaveShoppingListHandler(
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session,
    ICurrentUser currentUser,
    TimeProvider time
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
                var loaded = await access.LoadAsync(command.ListId, ShoppingListAction.Read, ct);
                if (!loaded.IsSuccess)
                {
                    return loaded.Failed<bool>();
                }
                var left = loaded.Value.RemoveMember(currentUser.Id!.Value, time.GetUtcNow());
                if (!left.IsSuccess)
                {
                    return left.Failed<bool>();
                }
                await repository.SaveChangesAsync(ct);
                return true;
            },
            cancellationToken
        );
        return result.WithoutValue();
    }
}
