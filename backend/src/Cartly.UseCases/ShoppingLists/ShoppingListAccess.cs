using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// Loads a list for the caller, if they may do <see cref="ShoppingListAction"/> to it. Checked
/// against the database on every request, never cached. A list the caller can't see is
/// <c>NotFound</c>, so its existence isn't revealed.
/// </summary>
public class ShoppingListAccess(IRepository<ShoppingList> repository, ICurrentUser currentUser)
{
    private readonly IRepository<ShoppingList> _repository = repository;
    private readonly ICurrentUser _currentUser = currentUser;

    public async Task<Result<ShoppingList>> LoadAsync(
        ShoppingListId id,
        ShoppingListAction action,
        CancellationToken cancellationToken,
        bool readOnly = false
    )
    {
        if (_currentUser.Id is null)
        {
            return Result<ShoppingList>.Unauthorized();
        }
        var list = await _repository.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(id, readOnly),
            cancellationToken
        );
        if (list is null || !list.IsOwnedBy(_currentUser.Id))
        {
            return Result<ShoppingList>.NotFound();
        }
        return list;
    }
}
