using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Items;

/// <summary>
/// The shape every item use case shares: load the list for someone on it,
/// apply the change, save, and return the list. The change is an intent that's safe to apply
/// again, so a save that loses a race reloads and retries (<see cref="ConcurrencyRetry"/>).
/// </summary>
public class ItemWrite(
    IRepository<ShoppingList> repository,
    ICurrentUser currentUser,
    IPersistenceSession session,
    ShoppingListDtoBuilder dtos
)
{
    private readonly IRepository<ShoppingList> _repository = repository;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IPersistenceSession _session = session;
    private readonly ShoppingListDtoBuilder _dtos = dtos;

    public ValueTask<Result<ShoppingListDto>> RunAsync(
        ShoppingListId listId,
        Func<ShoppingList, Result> change,
        CancellationToken cancellationToken
    ) =>
        ConcurrencyRetry.RunAsync<ShoppingListDto>(
            _session,
            async ct =>
            {
                var userId = _currentUser.Id;
                if (userId is null)
                {
                    return Result<ShoppingListDto>.Unauthorized();
                }
                var list = await _repository.FirstOrDefaultAsync(
                    new ShoppingListByIdSpecification(listId),
                    ct
                );
                // Anyone on the list may change its items; someone not on it never learns it exists.
                if (list is null || list.RoleOf(userId) is null)
                {
                    return Result<ShoppingListDto>.NotFound();
                }
                var result = change(list);
                if (!result.IsSuccess)
                {
                    return result;
                }
                await _repository.SaveChangesAsync(ct);
                return await _dtos.BuildAsync(list, ct);
            },
            cancellationToken
        );
}
