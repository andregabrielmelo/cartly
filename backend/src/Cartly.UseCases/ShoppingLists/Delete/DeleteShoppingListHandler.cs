using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;

namespace Cartly.UseCases.ShoppingLists.Delete;

/// <summary>
/// Deletes the list. A stale <c>If-Match</c> is 412; losing a race to another write is a
/// <c>ConcurrencyConflictException</c>, which Web answers with 409 (ADR 020).
/// </summary>
public class DeleteShoppingListHandler(
    ShoppingListAccess access,
    IRepository<ShoppingList> repository
) : ICommandHandler<DeleteShoppingListCommand, Result>
{
    public async ValueTask<Result> Handle(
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
            return loaded.Map();
        }
        if (!ConcurrencyResults.Matches(command.ExpectedVersion, loaded.Value.Version))
        {
            return ConcurrencyResults.StaleVersion();
        }
        await repository.DeleteAsync(loaded.Value, cancellationToken);
        return Result.Success();
    }
}
