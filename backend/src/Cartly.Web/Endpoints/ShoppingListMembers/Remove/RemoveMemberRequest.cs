namespace Cartly.Web.Endpoints.ShoppingListMembers.Remove;

public sealed class RemoveMemberRequest
{
    public Guid Id { get; set; }

    public int UserId { get; set; }
}
