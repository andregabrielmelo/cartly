namespace Cartly.Web.Endpoints.ShoppingListMembers.Add;

/// <summary>Your membership of the list: the list, you, and your role on it.</summary>
public sealed record AddMemberResponse(Guid ListId, int UserId, string Role);
