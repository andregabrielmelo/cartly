using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.ChangeStatus;

public class ChangeShoppingListStatusHandler(
    ShoppingListDtoBuilder dtos,
    ShoppingListAccess shoppingListAccess,
    IRepository<ShoppingList> repository,
    IPersistenceSession session,
    TimeProvider time
) : ICommandHandler<ChangeShoppingListStatusCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        ChangeShoppingListStatusCommand command,
        CancellationToken cancellationToken
    ) => ConcurrencyRetry.RunAsync(session, ct => ChangeAsync(command, ct), cancellationToken, 1);

    private async Task<Result<ShoppingListDto>> ChangeAsync(
        ChangeShoppingListStatusCommand command,
        CancellationToken cancellationToken
    )
    {
        var loaded = await shoppingListAccess.LoadAsync(
            command.Id,
            ShoppingListAction.Manage,
            cancellationToken
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Failed<ShoppingListDto>();
        }
        var list = loaded.Value;
        if (!ConcurrencyResults.Matches(command.ExpectedVersion, list.Version))
        {
            return ConcurrencyResults.StaleVersion<ShoppingListDto>();
        }

        var now = time.GetUtcNow();
        var result = command.Transition switch
        {
            ShoppingListTransition.Reopen => list.Reopen(now),
            ShoppingListTransition.Archive => list.Archive(),
            ShoppingListTransition.Restore => list.Restore(),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
        if (!result.IsSuccess)
        {
            return result.Failed<ShoppingListDto>();
        }
        await repository.SaveChangesAsync(cancellationToken);
        return await dtos.BuildAsync(list, cancellationToken);
    }
}
