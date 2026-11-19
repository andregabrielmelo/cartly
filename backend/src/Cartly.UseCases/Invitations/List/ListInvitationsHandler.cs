using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.Invitations.List;

public class ListInvitationsHandler(
    ShoppingListAccess access,
    IRepository<ListInvitation> invitations,
    TimeProvider time
) : IQueryHandler<ListInvitationsQuery, Result<IReadOnlyList<InvitationDto>>>
{
    public async ValueTask<Result<IReadOnlyList<InvitationDto>>> Handle(
        ListInvitationsQuery query,
        CancellationToken cancellationToken
    )
    {
        var loaded = await access.LoadAsync(
            query.ListId,
            ShoppingListAction.Manage,
            cancellationToken,
            readOnly: true
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Failed<IReadOnlyList<InvitationDto>>();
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
