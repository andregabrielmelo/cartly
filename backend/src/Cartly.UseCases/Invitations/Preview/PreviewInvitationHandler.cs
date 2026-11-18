using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.Invitations.Preview;

public class PreviewInvitationHandler(
    IRepository<ListInvitation> invitations,
    IRepository<ShoppingList> lists,
    IRepository<User> users,
    TimeProvider time
) : IQueryHandler<PreviewInvitationQuery, Result<InvitationPreviewDto>>
{
    public async ValueTask<Result<InvitationPreviewDto>> Handle(
        PreviewInvitationQuery query,
        CancellationToken cancellationToken
    )
    {
        var invitation = await invitations.FirstOrDefaultAsync(
            new ListInvitationByTokenSpecification(query.Token),
            cancellationToken
        );
        if (invitation is null || !invitation.IsOpen(time.GetUtcNow()))
        {
            return Result<InvitationPreviewDto>.NotFound(ListInvitationErrors.NotUsable);
        }
        var list = await lists.GetByIdAsync(invitation.ShoppingListId, cancellationToken);
        if (list is null)
        {
            return Result<InvitationPreviewDto>.NotFound(ListInvitationErrors.NotUsable);
        }
        var inviter = await users.GetByIdAsync(invitation.InvitedBy, cancellationToken);
        return new InvitationPreviewDto(
            list.Name,
            inviter?.Name,
            invitation.Role,
            invitation.InviteeEmail is not null
        );
    }
}
