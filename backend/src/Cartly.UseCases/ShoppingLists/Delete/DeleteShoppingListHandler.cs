using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Concurrency;

namespace Cartly.UseCases.ShoppingLists.Delete;

/// <summary>
/// Deletes the list, then its invitations, which open nothing without it (ADR 047). A stale
/// <c>If-Match</c> is 412; losing a race to another write throws from the save, and Web answers
/// 409 (ADR 020).
/// </summary>
public class DeleteShoppingListHandler(
    IRepository<ShoppingList> shoppingLists,
    IRepository<Invitation> invitations,
    ICurrentUser currentUser
) : ICommandHandler<DeleteShoppingListCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeleteShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return AuthenticationErrors.NotSignedIn;
        }

        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListWithInvitationsSpecification(command.Id),
            cancellationToken
        );

        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }

        if (!list.IsOwnedBy(userId))
        {
            return ShoppingListErrors.OwnerOnlyDelete;
        }

        if (!ConcurrencyErrors.Matches(command.ExpectedVersion, list))
        {
            return ConcurrencyErrors.StaleVersion;
        }

        InvitationId[] invitationIds = [.. list.Invitations.Select(link => link.InvitationId)];
        // The list first: if it loses a race, nothing is deleted, and if the second save fails, what
        // stays behind is an invitation that opens nothing.
        await shoppingLists.DeleteAsync(list, cancellationToken);
        if (invitationIds.Length > 0)
        {
            await invitations.DeleteRangeAsync(
                new InvitationsByIdsSpecification(invitationIds),
                cancellationToken
            );
        }

        return Result.Success;
    }
}
