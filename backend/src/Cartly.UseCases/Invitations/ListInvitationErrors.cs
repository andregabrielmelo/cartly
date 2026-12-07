using Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;

namespace Cartly.UseCases.Invitations;

/// <summary>
/// An invitation's failures handlers report, each a complete result returned as is
/// (<c>return ListInvitationErrors.NotUsable;</c>); Ardalis.Result converts it to any
/// <c>Result&lt;T&gt;</c>. Using an invitation that's no longer open is the aggregate's
/// <see cref="InvitationNotUsableException"/>, with the same message (ADR 032).
/// </summary>
public static class ListInvitationErrors
{
    /// <summary>
    /// The one answer for every token that can't be used (unknown, expired, revoked, used up, or
    /// for a list that's gone), so the answer can't be used to probe tokens.
    /// </summary>
    public static readonly Result NotUsable = Result.NotFound(
        InvitationNotUsableException.DefaultMessage
    );

    /// <summary>An invitation the owner is managing that's gone (revoked or expired away).</summary>
    public static readonly Result NotFound = Result.NotFound("This invitation no longer exists.");

    public static readonly Result WrongEmail = Result.Forbidden(
        "This invitation was sent to another email address. Sign in with that address, and confirm it, to accept."
    );

    public static readonly Result TooManyOpen = Result.Conflict(
        "A list can't have more than 20 open invitations. Revoke some first."
    );
}
