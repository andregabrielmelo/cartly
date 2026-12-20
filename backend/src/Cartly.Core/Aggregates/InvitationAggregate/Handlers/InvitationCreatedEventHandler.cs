using Cartly.Core.Aggregates.InvitationAggregate.Events;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Aggregates.UserAggregate;
using Mediator;

namespace Cartly.Core.Aggregates.InvitationAggregate.Handlers;

/// <summary>
/// Emails an email invitation's link to its invitee; a link invitation is the owner's to share. It
/// runs after the invitation and the list's link to it are saved, so it finds the list through the
/// link (ADR 047). A failed send is logged by the dispatcher
/// (<see cref="MediatorDomainEventDispatcher"/>) and never fails the request: the owner has the
/// link either way (ADR 046).
/// </summary>
public class InvitationCreatedEventHandler(
    IRepository<User> users,
    IRepository<ShoppingList> shoppingLists,
    IEmailSender emailSender
) : INotificationHandler<InvitationCreatedEvent>
{
    private readonly IRepository<User> _users = users;
    private readonly IRepository<ShoppingList> _shoppingLists = shoppingLists;
    private readonly IEmailSender _emailSender = emailSender;

    public async ValueTask Handle(
        InvitationCreatedEvent notification,
        CancellationToken cancellationToken
    )
    {
        if (notification.InviteeEmail is null)
        {
            return;
        }

        var inviter = await _users.GetByIdAsync(notification.InvitedBy, cancellationToken);
        var list = await _shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByInvitationIdSpecification(notification.InvitationId),
            cancellationToken
        );
        // Deleted since the invitation was saved: it no longer works, so there's nothing to send.
        if (inviter is null || list is null)
        {
            return;
        }

        await _emailSender.SendAsync(
            new InvitationEmail(
                notification.InviteeEmail.Address,
                inviter.Name.Value,
                list.Name.Value,
                notification.Token,
                notification.ExpiresAtUtc
            ),
            cancellationToken
        );
    }
}
