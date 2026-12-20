using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;

namespace Cartly.UseCases.Invitations.Preview;

public class PreviewInvitationHandler(
    IRepository<Invitation> invitations,
    IRepository<ShoppingList> shoppingLists,
    IRepository<User> users,
    ITokenHasher tokenHasher,
    TimeProvider time
) : IQueryHandler<PreviewInvitationQuery, Result<InvitationPreviewDto>>
{
    public async ValueTask<Result<InvitationPreviewDto>> Handle(
        PreviewInvitationQuery query,
        CancellationToken cancellationToken
    )
    {
        var invitation = await invitations.FirstOrDefaultAsync(
            new InvitationByTokenHashSpecification(tokenHasher.Hash(query.Token)),
            cancellationToken
        );
        if (invitation is null || !invitation.IsOpen(time.GetUtcNow()))
        {
            return InvitationErrors.NotUsable;
        }

        var shoppingList = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByInvitationIdSpecification(invitation.Id),
            cancellationToken
        );
        if (shoppingList is null)
        {
            return InvitationErrors.NotUsable;
        }

        var inviter = await users.GetByIdAsync(invitation.InvitedBy, cancellationToken);
        if (inviter is null)
        {
            return InvitationErrors.InviterNotFound;
        }

        return new InvitationPreviewDto(
            shoppingList.Id,
            shoppingList.Name,
            inviter.Name,
            invitation.InviteeEmail is not null
        );
    }
}
