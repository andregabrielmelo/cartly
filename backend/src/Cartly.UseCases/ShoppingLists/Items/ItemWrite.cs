using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Items;

/// <summary>
/// The shape every item use case shares: load the list for <see cref="ShoppingListAction.EditItems"/>,
/// apply the change, save, and return the list. The change is an intent that's safe to apply
/// again, so a save that loses a race reloads and retries (<see cref="ConcurrencyRetry"/>).
/// </summary>
public class ItemWrite(
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session
)
{
    private readonly ShoppingListAccess _access = access;
    private readonly IRepository<ShoppingList> _repository = repository;
    private readonly IPersistenceSession _session = session;

    public ValueTask<Result<ShoppingListDto>> RunAsync(
        ShoppingListId listId,
        Func<ShoppingList, Result> change,
        CancellationToken cancellationToken
    ) =>
        ConcurrencyRetry.RunAsync<ShoppingListDto>(
            _session,
            async ct =>
            {
                var loaded = await _access.LoadAsync(listId, ShoppingListAction.EditItems, ct);
                if (!loaded.IsSuccess)
                {
                    return loaded.Map(ShoppingListDto.From);
                }
                var list = loaded.Value;
                var result = change(list);
                if (!result.IsSuccess)
                {
                    return result.Map(_ => ShoppingListDto.From(list));
                }
                await _repository.SaveChangesAsync(ct);
                return ShoppingListDto.From(list);
            },
            cancellationToken
        );
}
