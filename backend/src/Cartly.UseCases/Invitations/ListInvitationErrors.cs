using Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;

namespace Cartly.UseCases.Invitations;

/// <summary>
/// An invitation's failures handlers report, each an <see cref="Error"/> returned as is
/// (<c>return ListInvitationErrors.NotUsable;</c>); an error converts to any
/// <c>Result&lt;T&gt;</c>. Using an invitation that's no longer open is the aggregate's
/// <see cref="InvitationNotUsableException"/>, with the same message (ADR 032).
/// </summary>
public static class ListInvitationErrors
{
    /// <summary>
    /// The one answer for every token that can't be used (unknown, expired, revoked, used up, or
    /// for a list that's gone), so the answer can't be used to probe tokens.
    /// </summary>
    public static readonly Error NotUsable = Error.NotFound(
        ErrorCodes.InvitationNotUsable,
        InvitationNotUsableException.DefaultMessage
    );

    /// <summary>An invitation the owner is managing that's gone (revoked or expired away).</summary>
    public static readonly Error NotFound = Error.NotFound(
        ErrorCodes.InvitationNotFound,
        "This invitation no longer exists."
    );

    public static readonly Error WrongEmail = Error.Forbidden(
        ErrorCodes.InvitationWrongEmail,
        "This invitation was sent to another email address. Sign in with that address, and confirm it, to accept."
    );

    public static readonly Error TooManyOpen = Error.Conflict(
        ErrorCodes.InvitationTooManyOpen,
        "A list can't have more than 20 open invitations. Revoke some first."
    );

    /// <summary>A revoke that lost a race to someone using the invitation.</summary>
    public static readonly Error UsedMeanwhile = Error.Conflict(
        ErrorCodes.InvitationUsedMeanwhile,
        "The invitation was used at the same time. Check the members."
    );

    /// <summary>The person who made the invitation no longer has a profile.</summary>
    public static readonly Error InviterNotFound = Error.NotFound(
        ErrorCodes.InvitationInviterNotFound,
        "Inviter not found."
    );
}
