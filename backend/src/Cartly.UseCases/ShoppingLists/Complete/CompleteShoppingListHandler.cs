using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Complete;

public class CompleteShoppingListHandler(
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
            return loaded.Map(list => new CompleteShoppingListResult(
                ShoppingListDto.From(list),
                null
            ));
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
            return completed.Map(_ => new CompleteShoppingListResult(
                ShoppingListDto.From(list),
                null
            ));
        }

        // One save: the completed list and its carry-over are written together, or not at all.
        if (completed.Value is { } carryOver)
        {
            await repository.AddAsync(carryOver, cancellationToken);
        }
        else
        {
            await repository.SaveChangesAsync(cancellationToken);
        }
        return new CompleteShoppingListResult(ShoppingListDto.From(list), completed.Value?.Id);
    }
}
