using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Errors;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.Invitations.Accept;

/// <summary>
/// One save uses the invitation and adds the member. The invitation's row version makes two
/// people racing for its last use conflict: the loser tries again, finds it used up, and gets
/// <c>NotFound</c>. The list's version does the same for two acceptances racing on the list.
/// </summary>
public class AcceptInvitationHandler(
    IRepository<ListInvitation> listInvitations,
    IRepository<ShoppingList> shoppingLists,
    IIdentityService identityService,
    IPersistenceSession session,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<AcceptInvitationCommand, Result<AcceptedInvitationDto>>
{
    public ValueTask<Result<AcceptedInvitationDto>> Handle(
        AcceptInvitationCommand command,
        CancellationToken cancellationToken
    ) => ConcurrencyRetry.RunAsync(session, ct => AcceptAsync(command, ct), cancellationToken);

    private async Task<Result<AcceptedInvitationDto>> AcceptAsync(
        AcceptInvitationCommand command,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return Result<AcceptedInvitationDto>.Unauthorized();
        }
        var userId = currentUser.Id.Value;
        var now = time.GetUtcNow();
        var invitation = await listInvitations.FirstOrDefaultAsync(
            new ListInvitationByTokenHashSpecification(InvitationTokens.Hash(command.Token)),
            cancellationToken
        );
        if (invitation is null || invitation.ShoppingListId != command.ListId)
        {
            return ListInvitationErrors.NotUsable;
        }

        var shoppingList = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(invitation.ShoppingListId),
            cancellationToken
        );
        if (shoppingList is null)
        {
            return ListInvitationErrors.NotUsable;
        }

        // Already on the list: nothing changes, and the invitation stays for someone else.
        var currentRole = shoppingList.RoleOf(userId);
        if (currentRole is not null)
        {
            return new AcceptedInvitationDto(shoppingList.Id, userId, currentRole.Value);
        }

        if (!invitation.IsOpen(now))
        {
            return ListInvitationErrors.NotUsable;
        }

        if (invitation.InviteeEmail is not null)
        {
            var account = await identityService.GetUserAsync(userId, cancellationToken);
            var confirmedEmail = account is { EmailConfirmed: true } ? account.Email : null;
            if (!invitation.AllowsEmail(confirmedEmail))
            {
                return ListInvitationErrors.WrongEmail;
            }
        }

        var used = invitation.Use(now);
        if (!used.IsSuccess)
        {
            return used;
        }

        var added = shoppingList.AddMember(userId, now);
        if (!added.IsSuccess)
        {
            return added;
        }

        // Both are tracked by the request's one unit of work, so this saves them together.
        await listInvitations.SaveChangesAsync(cancellationToken);
        return new AcceptedInvitationDto(shoppingList.Id, userId, ShoppingListRole.Member);
    }
}
