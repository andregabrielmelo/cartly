using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>Someone the owner shared the list with.</summary>
public class ShoppingListMember
{
    // For EF Core.
    private ShoppingListMember() { }

    internal ShoppingListMember(ShoppingListId listId, UserId userId, DateTimeOffset now)
    {
        ShoppingListId = listId;
        UserId = userId;
        JoinedAtUtc = now;
    }

    public ShoppingListId ShoppingListId { get; private set; }

    public UserId UserId { get; private set; }

    public DateTimeOffset JoinedAtUtc { get; private set; }
}
