using Cartly.Core.Aggregates.ListInvitationAggregate;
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
    IRepository<ListInvitation> invitations,
    IRepository<ShoppingList> lists,
    IIdentityService identity,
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
        if (currentUser.Id is not { } userId)
        {
            return Result<AcceptedInvitationDto>.Unauthorized();
        }
        var now = time.GetUtcNow();
        var invitation = await invitations.FirstOrDefaultAsync(
            new ListInvitationByTokenSpecification(command.Token),
            cancellationToken
        );
        var list = invitation is null
            ? null
            : await lists.FirstOrDefaultAsync(
                new ShoppingListByIdSpecification(invitation.ShoppingListId),
                cancellationToken
            );
        if (invitation is null || list is null)
        {
            return Result<AcceptedInvitationDto>.NotFound(ListInvitationErrors.NotUsable);
        }
        // Already on the list: nothing changes, and the invitation stays for someone else.
        if (list.RoleOf(userId) is not null)
        {
            return new AcceptedInvitationDto(list.Id);
        }
        if (!invitation.IsOpen(now))
        {
            return Result<AcceptedInvitationDto>.NotFound(ListInvitationErrors.NotUsable);
        }
        if (invitation.InviteeEmail is not null)
        {
            var account = await identity.GetUserAsync(userId, cancellationToken);
            var confirmedEmail = account is { EmailConfirmed: true } ? account.Email : null;
            if (!invitation.AllowsEmail(confirmedEmail))
            {
                return Result<AcceptedInvitationDto>.Forbidden(ListInvitationErrors.WrongEmail);
            }
        }

        var used = invitation.Use(now);
        if (!used.IsSuccess)
        {
            return used.Failed<AcceptedInvitationDto>();
        }
        var added = list.AddMember(userId, invitation.Role, now);
        if (!added.IsSuccess)
        {
            return added.Failed<AcceptedInvitationDto>();
        }
        // Both are tracked by the request's one unit of work, so this saves them together.
        await invitations.SaveChangesAsync(cancellationToken);
        return new AcceptedInvitationDto(list.Id);
    }
}
