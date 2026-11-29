using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Complete;

public class CompleteShoppingListHandler(
    ShoppingListDtoBuilder dtos,
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<CompleteShoppingListCommand, Result<CompleteShoppingListResult>>
{
    public ValueTask<Result<CompleteShoppingListResult>> Handle(
        CompleteShoppingListCommand command,
        CancellationToken cancellationToken
    ) => ConcurrencyRetry.RunAsync(session, ct => CompleteAsync(command, ct), cancellationToken, 1);

    private async Task<Result<CompleteShoppingListResult>> CompleteAsync(
        CompleteShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var loaded = await access.LoadAsync(
            command.Id,
            ShoppingListAction.EditItems,
            cancellationToken
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Failed<CompleteShoppingListResult>();
        }
        var list = loaded.Value;
        if (!ConcurrencyResults.Matches(command.ExpectedVersion, list.Version))
        {
            return ConcurrencyResults.StaleVersion<CompleteShoppingListResult>();
        }

        var completed = list.Complete(
            command.ShoppedOn,
            command.CarryOver,
            currentUser.Id!.Value,
            time.GetUtcNow()
        );
        if (!completed.IsSuccess)
        {
            return completed.Failed<CompleteShoppingListResult>();
        }

        // One save: the completed list and its carry-over are written together, or not at all.
        var carryOver = completed.Value;
        if (carryOver is not null)
        {
            await repository.AddAsync(carryOver, cancellationToken);
        }
        else
        {
            await repository.SaveChangesAsync(cancellationToken);
        }
        return new CompleteShoppingListResult(
            await dtos.BuildAsync(list, cancellationToken),
            completed.Value?.Id
        );
    }
}
