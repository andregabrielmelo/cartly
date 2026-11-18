using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Update;

public class UpdateShoppingListHandler(
    ShoppingListDtoBuilder dtos,
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session,
    TimeProvider time
) : ICommandHandler<UpdateShoppingListCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        UpdateShoppingListCommand command,
        CancellationToken cancellationToken
    ) => ConcurrencyRetry.RunAsync(session, ct => UpdateAsync(command, ct), cancellationToken, 1);

    private async Task<Result<ShoppingListDto>> UpdateAsync(
        UpdateShoppingListCommand command,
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
            return loaded.Failed<ShoppingListDto>();
        }
        var list = loaded.Value;
        if (!ConcurrencyResults.Matches(command.ExpectedVersion, list.Version))
        {
            return ConcurrencyResults.StaleVersion<ShoppingListDto>();
        }

        var now = time.GetUtcNow();
        var steps = new List<Func<Result>>();
        if (command.Name is { } name)
        {
            steps.Add(() => list.Rename(name, now));
        }
        if (command.ClearStore || command.Store is not null)
        {
            steps.Add(() => list.SetStore(command.ClearStore ? null : command.Store, now));
        }
        if (command.Currency is { } currency)
        {
            steps.Add(() => list.ChangeCurrency(currency, now));
        }
        if (command.ClearBudget || command.Budget is not null)
        {
            steps.Add(() => list.SetBudget(command.ClearBudget ? null : command.Budget, now));
        }
        foreach (var step in steps)
        {
            var result = step();
            if (!result.IsSuccess)
            {
                return result.Failed<ShoppingListDto>();
            }
        }

        await repository.SaveChangesAsync(cancellationToken);
        return await dtos.BuildAsync(list, cancellationToken);
    }
}
