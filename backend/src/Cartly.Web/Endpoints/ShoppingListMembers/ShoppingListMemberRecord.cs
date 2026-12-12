using Cartly.Web.Endpoints.Users;

namespace Cartly.Web.Endpoints.ShoppingListMembers;

/// <summary>Someone the list is shared with. <c>user</c> is null in a write's response.</summary>
public sealed record ShoppingListMemberRecord(
    int UserId,
    DateTimeOffset JoinedAtUtc,
    UserRecord? User
);
