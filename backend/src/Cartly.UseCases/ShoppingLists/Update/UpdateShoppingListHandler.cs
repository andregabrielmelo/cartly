using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Update;

public class UpdateShoppingListHandler(
    ShoppingListDtoBuilder dtos,
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session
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

        var steps = new List<Func<Result>>();
        if (command.Name is not null)
        {
            var name = command.Name.Value;
            steps.Add(() => list.Rename(name));
        }
        if (command.ClearStore || command.Store is not null)
        {
            steps.Add(() => list.SetStore(command.ClearStore ? null : command.Store));
        }
        if (command.Currency is not null)
        {
            var currency = command.Currency;
            steps.Add(() => list.ChangeCurrency(currency));
        }
        if (command.ClearBudget || command.Budget is not null)
        {
            steps.Add(() => list.SetBudget(command.ClearBudget ? null : command.Budget));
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
