using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Errors;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Delete;

/// <summary>
/// Deletes the list. A stale <c>If-Match</c> is 412; losing a race to another write is a
/// <c>ConcurrencyConflictException</c>, which Web answers with 409 (ADR 020).
/// </summary>
public class DeleteShoppingListHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser
) : ICommandHandler<DeleteShoppingListCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeleteShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return Result.Unauthorized();
        }

        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(command.Id),
            cancellationToken
        );

        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }

        if (!list.IsOwnedBy(userId))
        {
            return Result.Forbidden("Only the list's owner can delete it.");
        }

        if (!ConcurrencyResults.Matches(command.ExpectedVersion, list))
        {
            return ConcurrencyResults.StaleVersion();
        }

        await shoppingLists.DeleteAsync(list, cancellationToken);
        return Result.Success();
    }
}
