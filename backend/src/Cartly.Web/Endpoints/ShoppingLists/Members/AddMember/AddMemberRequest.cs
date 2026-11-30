namespace Cartly.Web.Endpoints.ShoppingLists.Members.AddMember;

/// <summary>
/// Joins the list with an invitation. The token stays in the body: it never goes in a URL.
/// </summary>
public sealed class AddMemberRequest
{
    /// <summary>The list's id, from the route; the one the invitation preview returned.</summary>
    public Guid Id { get; set; }

    /// <summary>The token from the invitation's link.</summary>
    public required string InvitationToken { get; set; }
}
