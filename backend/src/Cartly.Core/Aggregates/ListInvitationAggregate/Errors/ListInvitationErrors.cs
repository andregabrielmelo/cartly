namespace Cartly.Core.Aggregates.ListInvitationAggregate.Errors;

/// <summary>
/// An invitation's failures, each a complete result returned as is
/// (<c>return ListInvitationErrors.NotUsable;</c>); Ardalis.Result converts it to any
/// <c>Result&lt;T&gt;</c>.
/// </summary>
public static class ListInvitationErrors
{
    /// <summary>
    /// The one answer for every token that can't be used (unknown, expired, revoked, used up, or
    /// for a list that's gone), so the answer can't be used to probe tokens.
    /// </summary>
    public static readonly Result NotUsable = Result.NotFound(
        "This invitation is not valid. Ask for a new one."
    );

    public static readonly Result WrongEmail = Result.Forbidden(
        "This invitation was sent to another email address. Sign in with that address, and confirm it, to accept."
    );

    public static readonly Result TooManyOpen = Result.Conflict(
        "A list can't have more than 20 open invitations. Revoke some first."
    );

    public static readonly Result NotAMemberRole = Result.Invalid(
        new ValidationError("role", "An invitation makes an Editor or a Viewer.")
    );
}
