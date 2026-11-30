namespace Cartly.Web.Endpoints.ShoppingLists.Members.RemoveMember;

public sealed class RemoveMemberRequest
{
    public Guid Id { get; set; }

    public int UserId { get; set; }
}
