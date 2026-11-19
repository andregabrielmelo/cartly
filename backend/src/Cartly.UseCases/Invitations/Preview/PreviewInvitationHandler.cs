using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Errors;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.Invitations.Preview;

public class PreviewInvitationHandler(
    IRepository<ListInvitation> listInvitations,
    IRepository<ShoppingList> shoppingLists,
    IRepository<User> users,
    TimeProvider time
) : IQueryHandler<PreviewInvitationQuery, Result<InvitationPreviewDto>>
{
    public async ValueTask<Result<InvitationPreviewDto>> Handle(
        PreviewInvitationQuery query,
        CancellationToken cancellationToken
    )
    {
        var invitation = await listInvitations.FirstOrDefaultAsync(
            new ListInvitationByTokenSpecification(query.Token),
            cancellationToken
        );
        if (invitation is null || !invitation.IsOpen(time.GetUtcNow()))
        {
            return ListInvitationErrors.NotUsable;
        }

        var shippingList = await shoppingLists.GetByIdAsync(
            invitation.ShoppingListId,
            cancellationToken
        );
        if (shippingList is null)
        {
            return ListInvitationErrors.NotUsable;
        }

        var inviter = await users.GetByIdAsync(invitation.InvitedBy, cancellationToken);
        if (inviter is null)
        {
            return Result<InvitationPreviewDto>.NotFound("Inviter not found.");
        }

        return new InvitationPreviewDto(
            shippingList.Name,
            inviter.Name,
            invitation.Role,
            invitation.InviteeEmail is not null
        );
    }
}
