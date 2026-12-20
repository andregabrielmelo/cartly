using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.Invitations.Revoke;

public class RevokeInvitationHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    IRepository<Invitation> invitations,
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
            return AuthenticationErrors.NotSignedIn;
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListWithInvitationsSpecification(command.ListId),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }
        if (!list.IsOwnedBy(userId))
        {
            return ShoppingListErrors.OwnerOnlyRevokeInvitation;
        }

        // Another list's invitation is as unknown here as one that doesn't exist.
        var invitation = list.HasInvitation(command.InvitationId)
            ? await invitations.GetByIdAsync(command.InvitationId, cancellationToken)
            : null;
        if (invitation is null)
        {
            return InvitationErrors.NotFound;
        }

        invitation.Revoke(time.GetUtcNow());

        // A revoke racing a use can lose to it (409); either way the invitation is then spent or revoked.
        await invitations.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
