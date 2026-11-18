namespace Cartly.Core.Aggregates.ListInvitationAggregate;

public static class ListInvitationErrors
{
    /// <summary>
    /// The one answer for every token that can't be used (unknown, expired, revoked, used up, or
    /// for a list that's gone), so the answer can't be used to probe tokens.
    /// </summary>
    public const string NotUsable = "This invitation is not valid. Ask for a new one.";

    public const string WrongEmail =
        "This invitation was sent to another email address. Sign in with that address, and confirm it, to accept.";

    public const string TooManyOpen =
        "A list can't have more than 20 open invitations. Revoke some first.";

    public const string NotAMemberRole = "An invitation makes an Editor or a Viewer.";
}
