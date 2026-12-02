using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Errors;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.Invitations.List;

public class ListInvitationsHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    IRepository<ListInvitation> invitations,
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
            return Result<IReadOnlyList<InvitationDto>>.Unauthorized();
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(query.ListId),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }
        if (!list.IsOwnedBy(userId))
        {
            return Result<IReadOnlyList<InvitationDto>>.Forbidden(
                "Only the list's owner can see its invitations."
            );
        }

        var openInvitations = await invitations.ListAsync(
            new OpenInvitationsForListSpecification(query.ListId, time.GetUtcNow()),
            cancellationToken
        );
        return Result<IReadOnlyList<InvitationDto>>.Success([
            .. openInvitations.Select(InvitationDto.From),
        ]);
    }
}
