using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Aggregates.UserAggregate.Specifications;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// Builds a <see cref="ShoppingListDto"/> for the caller: the list, their role on it, and the
/// names of the people it's shared with. Items added or checked by someone no longer on the list
/// have no name here, so they show as a former member.
/// </summary>
public class ShoppingListDtoBuilder(IRepository<User> users, ICurrentUser currentUser)
{
    private readonly IRepository<User> _users = users;
    private readonly ICurrentUser _currentUser = currentUser;

    public async Task<ShoppingListDto> BuildAsync(
        ShoppingList list,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(list);
        var roles = list.Members.ToDictionary(
            member => member.UserId,
            _ => ShoppingListRole.Member
        );
        roles[list.OwnerId] = ShoppingListRole.Owner;
        var profiles = await _users.ListAsync(
            new UsersByIdsSpecification([.. roles.Keys]),
            cancellationToken
        );
        var people = profiles
            .Select(user => new ShoppingListPersonDto(user.Id, user.Name, roles[user.Id]))
            .OrderBy(person => person.Role)
            .ThenBy(person => person.Name.Value, StringComparer.CurrentCulture)
            .ToList();
        return ShoppingListDto.From(
            list,
            list.RoleOf(_currentUser.Id) ?? ShoppingListRole.Member,
            people
        );
    }
}
