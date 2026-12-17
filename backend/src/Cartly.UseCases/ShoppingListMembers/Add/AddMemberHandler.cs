using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Invitations;

namespace Cartly.UseCases.ShoppingListMembers.Add;

/// <summary>
/// One save uses the invitation and adds the member. The invitation's version
/// (<c>IHasOptimisticLock</c>) makes two people racing for its last use conflict: the loser's save
/// throws, which Web answers with 409, or it gets <c>NotFound</c> if it read the
/// invitation after the other had used it up. The list's version does the same for two
/// acceptances racing on the list.
/// </summary>
public class AddMemberHandler(
    IRepository<Invitation> invitations,
    IRepository<ShoppingList> shoppingLists,
    IIdentityService identityService,
    ICurrentUser currentUser,
    ITokenHasher tokenHasher,
    TimeProvider time
) : ICommandHandler<AddMemberCommand, Result<AcceptedInvitationDto>>
{
    public async ValueTask<Result<AcceptedInvitationDto>> Handle(
        AddMemberCommand command,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return AuthenticationErrors.NotSignedIn;
        }
        var userId = currentUser.Id.Value;
        var now = time.GetUtcNow();
        var invitation = await invitations.FirstOrDefaultAsync(
            new InvitationByTokenHashSpecification(tokenHasher.Hash(command.Token)),
            cancellationToken
        );
        if (invitation is null)
        {
            return InvitationErrors.NotUsable;
        }

        var shoppingList = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListWithInvitationsSpecification(command.ListId),
            cancellationToken
        );
        // A token for another list is as unusable as an unknown one.
        if (shoppingList is null || !shoppingList.HasInvitation(invitation.Id))
        {
            return InvitationErrors.NotUsable;
        }

        // Already on the list: nothing changes, and the invitation stays for someone else.
        var currentRole = shoppingList.RoleOf(userId);
        if (currentRole is not null)
        {
            return new AcceptedInvitationDto(shoppingList.Id, userId, currentRole.Value);
        }

        if (!invitation.IsOpen(now))
        {
            return InvitationErrors.NotUsable;
        }

        if (invitation.InviteeEmail is not null)
        {
            var account = await identityService.GetUserAsync(userId, cancellationToken);
            var confirmedEmail = account is { EmailConfirmed: true } ? account.Email : null;
            if (!invitation.AllowsEmail(confirmedEmail))
            {
                return InvitationErrors.WrongEmail;
            }
        }

        // Open was checked above; a full list throws TooManyMembersException (409).
        invitation.Use(now);
        shoppingList.AddMember(userId, now);

        // Both are tracked by the request's one unit of work, so this saves them together.
        await invitations.SaveChangesAsync(cancellationToken);
        return new AcceptedInvitationDto(shoppingList.Id, userId, ShoppingListRole.Member);
    }
}
