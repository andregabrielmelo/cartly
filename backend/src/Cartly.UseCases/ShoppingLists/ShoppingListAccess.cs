using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// Loads a list for the caller, if their role allows <see cref="ShoppingListAction"/> (ADR 021):
/// anyone without a role gets <c>NotFound</c>, so a list's existence isn't revealed, and a member
/// trying what only the owner may do gets <c>Forbidden</c>. Checked against the database on
/// every request, never cached, so a removed member loses access at once.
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
        var role = list?.RoleOf(_currentUser.Id);
        if (list is null || role is null)
        {
            return Result<ShoppingList>.NotFound();
        }
        return Allows(role.Value, action)
            ? list
            : Result<ShoppingList>.Forbidden("Only the list's owner can do this.");
    }

    public static bool Allows(ShoppingListRole role, ShoppingListAction action) =>
        action != ShoppingListAction.Manage || role == ShoppingListRole.Owner;
}
