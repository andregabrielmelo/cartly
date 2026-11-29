using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Delete;

public class DeleteShoppingListHandler(
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session
) : ICommandHandler<DeleteShoppingListCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeleteShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await ConcurrencyRetry.RunAsync(
            session,
            ct => DeleteAsync(command, ct),
            cancellationToken,
            1
        );
        return result.WithoutValue();
    }

    private async Task<Result<bool>> DeleteAsync(
        DeleteShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var loaded = await access.LoadAsync(
            command.Id,
            ShoppingListAction.Manage,
            cancellationToken
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Map(_ => true);
        }
        if (!ConcurrencyResults.Matches(command.ExpectedVersion, loaded.Value.Version))
        {
            return ConcurrencyResults.StaleVersion<bool>();
        }
        await repository.DeleteAsync(loaded.Value, cancellationToken);
        return true;
    }
}
