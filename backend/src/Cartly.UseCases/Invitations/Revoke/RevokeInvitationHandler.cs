using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.Invitations.Revoke;

public class RevokeInvitationHandler(
    ShoppingListAccess shoppingListAccess,
    IRepository<ListInvitation> listInvitations,
    TimeProvider time
) : ICommandHandler<RevokeInvitationCommand, Result>
{
    public async ValueTask<Result> Handle(
        RevokeInvitationCommand command,
        CancellationToken cancellationToken
    )
    {
        var loaded = await shoppingListAccess.LoadAsync(
            command.ListId,
            ShoppingListAction.Manage,
            cancellationToken,
            readOnly: true
        );
        if (!loaded.IsSuccess)
        {
            return loaded.WithoutValue();
        }

        var invitation = await listInvitations.FirstOrDefaultAsync(
            new ListInvitationByIdSpecification(command.ListId, command.InvitationId),
            cancellationToken
        );
        if (invitation is null)
        {
            return Result.NotFound();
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
