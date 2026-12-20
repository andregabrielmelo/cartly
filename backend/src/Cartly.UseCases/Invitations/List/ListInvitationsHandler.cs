using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.Invitations.List;

public class ListInvitationsHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    IRepository<Invitation> invitations,
    TimeProvider time
) : IQueryHandler<ListInvitationsQuery, Result<IReadOnlyList<InvitationDto>>>
{
    public async ValueTask<Result<IReadOnlyList<InvitationDto>>> Handle(
        ListInvitationsQuery query,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return AuthenticationErrors.NotSignedIn;
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListWithInvitationsSpecification(query.ListId),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }
        if (!list.IsOwnedBy(userId))
        {
            return ShoppingListErrors.OwnerOnlyListInvitations;
        }

        var openInvitations = await invitations.ListAsync(
            new OpenInvitationsByIdsSpecification(
                [.. list.Invitations.Select(link => link.InvitationId)],
                time.GetUtcNow()
            ),
            cancellationToken
        );
        IReadOnlyList<InvitationDto> dtos = [.. openInvitations.Select(InvitationDto.From)];
        return dtos;
    }
}
