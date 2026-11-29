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
    IRepository<ShoppingList> shippingLists,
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
            new ListInvitationByTokenSpecification(command.Token),
            cancellationToken
        );
        if (invitation is null)
        {
            return ListInvitationErrors.NotUsable;
        }

        var shippingList = await shippingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(invitation.ShoppingListId),
            cancellationToken
        );
        if (shippingList is null)
        {
            return ListInvitationErrors.NotUsable;
        }

        // Already on the list: nothing changes, and the invitation stays for someone else.
        if (shippingList.RoleOf(userId) is not null)
        {
            return new AcceptedInvitationDto(shippingList.Id);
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
            return used.Failed<AcceptedInvitationDto>();
        }

        var added = shippingList.AddMember(userId, invitation.Role, now);
        if (!added.IsSuccess)
        {
            return added.Failed<AcceptedInvitationDto>();
        }

        // Both are tracked by the request's one unit of work, so this saves them together.
        await listInvitations.SaveChangesAsync(cancellationToken);
        return new AcceptedInvitationDto(shippingList.Id);
    }
}
