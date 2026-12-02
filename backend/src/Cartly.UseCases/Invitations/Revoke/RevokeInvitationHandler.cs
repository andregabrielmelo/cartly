using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Errors;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Errors;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.Invitations.Revoke;

public class RevokeInvitationHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    IRepository<ListInvitation> listInvitations,
    TimeProvider time
) : ICommandHandler<RevokeInvitationCommand, Result>
{
    public async ValueTask<Result> Handle(
        RevokeInvitationCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return Result.Unauthorized();
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(command.ListId),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }
        if (!list.IsOwnedBy(userId))
        {
            return Result.Forbidden("Only the list's owner can revoke its invitations.");
        }

        var invitation = await listInvitations.FirstOrDefaultAsync(
            new ListInvitationByIdSpecification(command.ListId, command.InvitationId),
            cancellationToken
        );
        if (invitation is null)
        {
            return ListInvitationErrors.NotFound;
        }

        invitation.Revoke(time.GetUtcNow());

        // A revoke racing a use can lose to it; either way the invitation is then spent or revoked.
        try
        {
            await listInvitations.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Conflict("The invitation was used at the same time. Check the members.");
        }

        return Result.Success();
    }
}
