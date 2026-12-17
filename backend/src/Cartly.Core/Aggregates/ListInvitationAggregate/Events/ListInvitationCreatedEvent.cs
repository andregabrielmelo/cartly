using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ListInvitationAggregate.Events;

/// <summary>
/// Represents an event raised when someone is invited to a list, by email or by a link. It carries
/// the token because nothing else can: the invitation keeps only its hash, so a handler couldn't
/// load it. The token is a secret and the address personal data, so never log or store this event.
/// </summary>
/// <param name="InvitationId">The identifier of the new invitation.</param>
/// <param name="ShoppingListId">The identifier of the list it's for.</param>
/// <param name="InvitedBy">The identifier of the user who invites.</param>
/// <param name="InviteeEmail">The invitee's address; <c>null</c> for a link.</param>
/// <param name="Token">The invitation's token.</param>
/// <param name="ExpiresAtUtc">When the invitation stops working.</param>
public sealed record ListInvitationCreatedEvent(
    ListInvitationId InvitationId,
    ShoppingListId ShoppingListId,
    UserId InvitedBy,
    EmailAddress? InviteeEmail,
    string Token,
    DateTimeOffset ExpiresAtUtc
) : DomainEventBase;
