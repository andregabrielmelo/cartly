using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// A list: its own properties, and its relations (items, members, and the users behind the owner
/// and the members). <paramref name="Owner"/> and each member's user are filled in only when the
/// names were loaded (reading the list); a write's response leaves them null.
/// </summary>
public sealed record ShoppingListDto(
    ShoppingListId Id,
    UserId OwnerId,
    ShoppingListName Name,
    StoreName? Store,
    Currency Currency,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int Version,
    ShoppingListTotals Totals,
    UserSummaryDto? Owner,
    IReadOnlyList<ShoppingListItemDto> Items,
    IReadOnlyList<ShoppingListMemberDto> Members
)
{
    /// <param name="list">The list.</param>
    /// <param name="names">The names of the owner and the members, when they were loaded.</param>
    public static ShoppingListDto From(
        ShoppingList list,
        IReadOnlyDictionary<UserId, UserName>? names = null
    )
    {
        ArgumentNullException.ThrowIfNull(list);
        return new(
            list.Id,
            list.OwnerId,
            list.Name,
            list.Store,
            list.Currency,
            list.CreatedAtUtc,
            list.UpdatedAtUtc,
            list.Version,
            list.Totals,
            UserSummaryDto.From(list.OwnerId, names),
            [.. list.Items.OrderBy(item => item.Position).Select(ShoppingListItemDto.From)],
            [
                .. list
                    .Members.OrderBy(member => member.JoinedAtUtc)
                    .Select(member => new ShoppingListMemberDto(
                        member.UserId,
                        member.JoinedAtUtc,
                        UserSummaryDto.From(member.UserId, names)
                    )),
            ]
        );
    }
}

/// <summary>Someone the list is shared with: a <c>ShoppingListMember</c> and its user.</summary>
public sealed record ShoppingListMemberDto(
    UserId UserId,
    DateTimeOffset JoinedAtUtc,
    UserSummaryDto? User
);

/// <summary>The user behind a list's owner or member, by name.</summary>
public sealed record UserSummaryDto(UserId Id, UserName Name)
{
    /// <summary>The user named in <paramref name="names"/>, or null when they weren't loaded.</summary>
    public static UserSummaryDto? From(UserId id, IReadOnlyDictionary<UserId, UserName>? names) =>
        names is not null && names.TryGetValue(id, out var name) ? new(id, name) : null;
}

public sealed record ShoppingListItemDto(
    ShoppingListItemId Id,
    ShoppingListItemName Name,
    ShoppingListItemNote? Note,
    decimal? Quantity,
    MeasurementUnit? Unit,
    decimal? UnitPrice,
    decimal? LineTotal,
    bool IsChecked,
    UserId AddedBy,
    DateTimeOffset AddedAtUtc,
    UserId? CheckedBy,
    DateTimeOffset? CheckedAtUtc
)
{
    public static ShoppingListItemDto From(ShoppingListItem item) =>
        new(
            item.Id,
            item.Name,
            item.Note,
            item.Quantity?.Value,
            item.Quantity?.Unit,
            item.UnitPrice?.Amount,
            item.LineTotal?.Amount,
            item.IsChecked,
            item.AddedBy,
            item.AddedAtUtc,
            item.CheckedBy,
            item.CheckedAtUtc
        );
}

/// <summary>A list on the lists page, with its totals but not its items.</summary>
public sealed record ShoppingListSummaryDto(
    ShoppingListId Id,
    ShoppingListName Name,
    StoreName? Store,
    Currency Currency,
    DateTimeOffset UpdatedAtUtc,
    int ItemCount,
    int CheckedItemCount,
    int PricedItemCount,
    decimal Total,
    decimal CartTotal,
    ShoppingListRole YourRole,
    UserName OwnerName
);
